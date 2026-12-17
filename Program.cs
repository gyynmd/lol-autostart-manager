using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

namespace LolAutostartTool
{
    internal static class RegTool
    {
        private const string RunKeyPath = @"Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Run";
        private const string StartupApprovedPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run32";
        private const string SavedSettingsPath = @"Software\LolAutostartTool";
        private const string SavedGamePathValue = "GamePath";
        private const string ValueName = "Client_26";

        private static SecurityIdentifier CurrentSid()
        {
            return WindowsIdentity.GetCurrent().User;
        }

        public static string GetClient26RawPath()
        {
            using (RegistryKey k = Registry.LocalMachine.OpenSubKey(RunKeyPath, false))
            {
                if (k == null) return null;
                return k.GetValue(ValueName) as string;
            }
        }

        public static bool RunValueExists()
        {
            using (RegistryKey k = Registry.LocalMachine.OpenSubKey(RunKeyPath, false))
            {
                if (k == null) return false;
                return Array.IndexOf(k.GetValueNames(), ValueName) >= 0;
            }
        }

        public static bool DenyPresent()
        {
            using (RegistryKey k = Registry.LocalMachine.OpenSubKey(RunKeyPath, false))
            {
                if (k == null) return false;
                RegistrySecurity sec = k.GetAccessControl();
                AuthorizationRuleCollection rules = sec.GetAccessRules(true, true, typeof(SecurityIdentifier));
                SecurityIdentifier sid = CurrentSid();
                foreach (RegistryAccessRule r in rules)
                {
                    if (r.AccessControlType == AccessControlType.Deny &&
                        r.IdentityReference.Equals(sid) &&
                        (r.RegistryRights & RegistryRights.SetValue) == RegistryRights.SetValue)
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        private static void RemoveDeny()
        {
            using (RegistryKey k = Registry.LocalMachine.OpenSubKey(
                RunKeyPath,
                RegistryKeyPermissionCheck.ReadWriteSubTree,
                RegistryRights.ReadPermissions | RegistryRights.ChangePermissions))
            {
                if (k == null) throw new InvalidOperationException("找不到注册表键：" + RunKeyPath);
                RegistrySecurity sec = k.GetAccessControl();
                RegistryAccessRule rule = new RegistryAccessRule(
                    CurrentSid(),
                    RegistryRights.SetValue,
                    InheritanceFlags.None,
                    PropagationFlags.None,
                    AccessControlType.Deny);
                if (sec.RemoveAccessRule(rule)) k.SetAccessControl(sec);
            }
        }

        private static void AddDeny()
        {
            using (RegistryKey k = Registry.LocalMachine.OpenSubKey(
                RunKeyPath,
                RegistryKeyPermissionCheck.ReadWriteSubTree,
                RegistryRights.ReadPermissions | RegistryRights.ChangePermissions))
            {
                if (k == null) throw new InvalidOperationException("找不到注册表键：" + RunKeyPath);
                RegistrySecurity sec = k.GetAccessControl();
                RegistryAccessRule rule = new RegistryAccessRule(
                    CurrentSid(),
                    RegistryRights.SetValue,
                    InheritanceFlags.None,
                    PropagationFlags.None,
                    AccessControlType.Deny);
                sec.AddAccessRule(rule);
                k.SetAccessControl(sec);
            }
        }

        private static void DeleteRunValue()
        {
            using (RegistryKey k = Registry.LocalMachine.OpenSubKey(RunKeyPath, true))
            {
                if (k == null) return;
                if (Array.IndexOf(k.GetValueNames(), ValueName) >= 0)
                {
                    k.DeleteValue(ValueName, false);
                }
            }
        }

        public static bool StartupApprovedValueExists()
        {
            using (RegistryKey k = Registry.LocalMachine.OpenSubKey(StartupApprovedPath, false))
            {
                if (k == null) return false;
                return k.GetValue(ValueName) != null;
            }
        }

        public static bool IsStartupDisabled()
        {
            using (RegistryKey k = Registry.LocalMachine.OpenSubKey(StartupApprovedPath, false))
            {
                if (k == null) return false;
                byte[] data = k.GetValue(ValueName) as byte[];
                return data != null && data.Length > 0 && data[0] == 3;
            }
        }

        private static void SetStartupDisabled(bool disabled)
        {
            using (RegistryKey k = Registry.LocalMachine.CreateSubKey(StartupApprovedPath))
            {
                if (disabled)
                {
                    byte[] data = new byte[12];
                    data[0] = 3;
                    byte[] ft = BitConverter.GetBytes(DateTime.UtcNow.ToFileTimeUtc());
                    Array.Copy(ft, 0, data, 4, 8);
                    k.SetValue(ValueName, data, RegistryValueKind.Binary);
                }
                else
                {
                    if (Array.IndexOf(k.GetValueNames(), ValueName) >= 0)
                    {
                        k.DeleteValue(ValueName, false);
                    }
                }
            }
        }

        public static void Block()
        {
            RemoveDeny();
            DeleteRunValue();
            SetStartupDisabled(true);
            AddDeny();
        }

        public static void Restore()
        {
            RemoveDeny();
            SetStartupDisabled(false);
        }

        private static string ReadSavedGamePath()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(SavedSettingsPath, false))
                {
                    if (k == null) return null;
                    return k.GetValue(SavedGamePathValue) as string;
                }
            }
            catch
            {
                return null;
            }
        }

        public static void SaveGamePath(string dir)
        {
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(SavedSettingsPath))
            {
                k.SetValue(SavedGamePathValue, dir, RegistryValueKind.String);
            }
        }

        public static bool IsValidGameDir(string dir)
        {
            if (string.IsNullOrEmpty(dir)) return false;
            try
            {
                return File.Exists(Path.Combine(dir, "TCLS", "client.exe"));
            }
            catch
            {
                return false;
            }
        }

        public static string NormalizeGameDir(string selected)
        {
            if (string.IsNullOrEmpty(selected)) return null;
            try
            {
                string s = selected.Trim().Trim('"');
                if (IsValidGameDir(s)) return s;
                string parent = Path.GetDirectoryName(s);
                if (parent != null && IsValidGameDir(parent)) return parent;
                if (parent != null)
                {
                    string grand = Path.GetDirectoryName(parent);
                    if (grand != null && IsValidGameDir(grand)) return grand;
                }
            }
            catch
            {
            }
            return null;
        }

        private static string WalkUpForGameDir(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            try
            {
                string cur = path.Trim();
                int q = cur.IndexOf('"');
                if (q == 0)
                {
                    int q2 = cur.IndexOf('"', 1);
                    if (q2 > 0) cur = cur.Substring(1, q2 - 1);
                }
                else
                {
                    int comma = cur.IndexOf(',');
                    if (comma > 0) cur = cur.Substring(0, comma).Trim().Trim('"');
                }
                if (File.Exists(cur)) cur = Path.GetDirectoryName(cur);
                for (int i = 0; i < 6 && !string.IsNullOrEmpty(cur); i++)
                {
                    if (IsValidGameDir(cur)) return cur;
                    cur = Path.GetDirectoryName(cur);
                }
            }
            catch
            {
            }
            return null;
        }

        public static string DetectGameDir(out string source)
        {
            string raw = GetClient26RawPath();
            if (!string.IsNullOrEmpty(raw))
            {
                string dir = WalkUpForGameDir(raw);
                if (dir != null)
                {
                    source = "注册表 Client_26";
                    return dir;
                }
            }

            string saved = ReadSavedGamePath();
            if (IsValidGameDir(saved))
            {
                source = "已保存的设置";
                return saved;
            }

            string[] uninstallBases = new string[]
            {
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall",
                @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall"
            };
            foreach (string basePath in uninstallBases)
            {
                try
                {
                    using (RegistryKey baseKey = Registry.LocalMachine.OpenSubKey(basePath, false))
                    {
                        if (baseKey == null) continue;
                        foreach (string subName in baseKey.GetSubKeyNames())
                        {
                            using (RegistryKey sub = baseKey.OpenSubKey(subName, false))
                            {
                                if (sub == null) continue;
                                string display = sub.GetValue("DisplayName") as string;
                                if (string.IsNullOrEmpty(display)) continue;
                                bool match = display.IndexOf("英雄联盟", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                             display.IndexOf("League of Legends", StringComparison.OrdinalIgnoreCase) >= 0;
                                if (!match) continue;
                                string[] candidates = new string[]
                                {
                                    sub.GetValue("InstallLocation") as string,
                                    sub.GetValue("DisplayIcon") as string,
                                    sub.GetValue("UninstallString") as string
                                };
                                foreach (string c in candidates)
                                {
                                    string dir = WalkUpForGameDir(c);
                                    if (dir != null)
                                    {
                                        source = "安装记录";
                                        return dir;
                                    }
                                }
                            }
                        }
                    }
                }
                catch
                {
                }
            }

            string[] rels = new string[]
            {
                @"Game\League of Legends",
                @"Games\League of Legends",
                @"League of Legends",
                @"Program Files\League of Legends",
                @"Program Files (x86)\League of Legends"
            };
            try
            {
                foreach (DriveInfo drv in DriveInfo.GetDrives())
                {
                    if (!drv.IsReady || drv.DriveType != DriveType.Fixed) continue;
                    foreach (string rel in rels)
                    {
                        string cand = Path.Combine(drv.RootDirectory.FullName, rel);
                        if (IsValidGameDir(cand))
                        {
                            source = "游戏目录探测";
                            return cand;
                        }
                    }
                }
            }
            catch
            {
            }

            source = null;
            return null;
        }

        public static string GetStatusText()
        {
            bool runValue = RunValueExists();
            bool deny = DenyPresent();
            bool startupDisabled = IsStartupDisabled();
            bool startupEntry = StartupApprovedValueExists();
            string rawPath = GetClient26RawPath();
            string dirSource;
            string gameDir = DetectGameDir(out dirSource);

            string startupState;
            if (!startupEntry) startupState = "未设置";
            else if (startupDisabled) startupState = "已禁用";
            else startupState = "已启用";

            StringBuilder sb = new StringBuilder();
            sb.AppendLine("当前用户：" + WindowsIdentity.GetCurrent().Name);
            sb.AppendLine("Client_26 当前路径：" + (string.IsNullOrEmpty(rawPath) ? "不存在（已被删除）" : rawPath));
            if (gameDir != null)
                sb.AppendLine("LOL 游戏目录：" + gameDir + "（来源：" + dirSource + "）");
            else
                sb.AppendLine("LOL 游戏目录：未检测到（可点击下方“选择游戏目录”）");
            sb.AppendLine("写入拦截（拒绝 SetValue）：" + (deny ? "已启用" : "未启用"));
            sb.AppendLine("开机启动状态（StartupApproved）：" + startupState);
            sb.AppendLine();
            if (deny && !runValue)
                sb.Append("结论：已屏蔽，LOL 启动器无法再写入开机自启项。");
            else if (deny && runValue)
                sb.Append("结论：写入已拦截，但旧的自启动值仍存在。");
            else if (!deny && runValue)
                sb.Append("结论：未屏蔽，开机时会自动启动 LOL 相关程序。");
            else
                sb.Append("结论：当前无自启项，但未加写入拦截；启动 LOL 后会重新添加。");
            return sb.ToString();
        }
    }

    internal sealed class HelpForm : Form
    {
        public HelpForm(string text)
        {
            Text = "LOL 开机自启屏蔽说明及恢复方法";
            ClientSize = new Size(780, 600);
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = false;
            Font = new Font("Microsoft YaHei UI", 9F);

            TextBox box = new TextBox();
            box.Multiline = true;
            box.ReadOnly = true;
            box.ScrollBars = ScrollBars.Both;
            box.WordWrap = false;
            box.Font = new Font("Microsoft YaHei UI", 9F);
            box.Location = new Point(8, 8);
            box.Size = new Size(764, 544);
            box.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            box.Text = text.Replace("\r\n", "\n").Replace("\r", "\n").Replace("\n", "\r\n");
            Controls.Add(box);

            Button close = new Button();
            close.Text = "关闭";
            close.Size = new Size(80, 28);
            close.Location = new Point(692, 562);
            close.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            close.Click += new EventHandler(OnCloseClick);
            Controls.Add(close);
        }

        private void OnCloseClick(object sender, EventArgs e)
        {
            Close();
        }
    }

    internal sealed class MainForm : Form
    {
        private readonly Label statusLabel;

        public MainForm()
        {
            Text = "LOL 开机自启管理";
            ClientSize = new Size(510, 392);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = true;
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Microsoft YaHei UI", 9F);
            AutoScaleMode = AutoScaleMode.Font;

            Label title = new Label();
            title.Text = "LOL（英雄联盟国服）开机自启拦截";
            title.Font = new Font("Microsoft YaHei UI", 12F, FontStyle.Bold);
            title.Location = new Point(16, 14);
            title.AutoSize = true;
            Controls.Add(title);

            Label sub = new Label();
            sub.Text = "屏蔽后，TCLS\\client.exe 每次启动时都无法再写入 Client_26 自启动项。";
            sub.Location = new Point(18, 46);
            sub.Size = new Size(476, 20);
            sub.ForeColor = Color.DimGray;
            Controls.Add(sub);

            GroupBox group = new GroupBox();
            group.Text = "当前状态";
            group.Location = new Point(16, 74);
            group.Size = new Size(478, 200);
            Controls.Add(group);

            statusLabel = new Label();
            statusLabel.Location = new Point(12, 24);
            statusLabel.Size = new Size(454, 170);
            statusLabel.AutoSize = false;
            group.Controls.Add(statusLabel);

            Button btnBlock = new Button();
            btnBlock.Text = "屏蔽开机自启";
            btnBlock.Location = new Point(16, 283);
            btnBlock.Size = new Size(142, 34);
            Controls.Add(btnBlock);

            Button btnRestore = new Button();
            btnRestore.Text = "恢复默认（撤销屏蔽）";
            btnRestore.Location = new Point(164, 283);
            btnRestore.Size = new Size(170, 34);
            Controls.Add(btnRestore);

            Button btnRefresh = new Button();
            btnRefresh.Text = "刷新状态";
            btnRefresh.Location = new Point(340, 283);
            btnRefresh.Size = new Size(144, 34);
            Controls.Add(btnRefresh);

            Label note = new Label();
            note.Text = "提示：运行需要管理员权限；恢复默认后，下次启动 LOL 会重新写入自启项。";
            note.Location = new Point(18, 323);
            note.Size = new Size(474, 20);
            note.ForeColor = Color.DimGray;
            Controls.Add(note);

            LinkLabel linkHelp = new LinkLabel();
            linkHelp.Text = "查看说明（内置）";
            linkHelp.Location = new Point(18, 349);
            linkHelp.AutoSize = true;
            Controls.Add(linkHelp);

            LinkLabel linkPick = new LinkLabel();
            linkPick.Text = "选择游戏目录";
            linkPick.Location = new Point(160, 349);
            linkPick.AutoSize = true;
            Controls.Add(linkPick);

            Button btnClose = new Button();
            btnClose.Text = "退出";
            btnClose.Location = new Point(404, 343);
            btnClose.Size = new Size(80, 30);
            Controls.Add(btnClose);

            btnBlock.Click += new EventHandler(OnBlockClick);
            btnRestore.Click += new EventHandler(OnRestoreClick);
            btnRefresh.Click += new EventHandler(OnRefreshClick);
            btnClose.Click += new EventHandler(OnCloseClick);
            linkHelp.LinkClicked += new LinkLabelLinkClickedEventHandler(OnHelpLinkClicked);
            linkPick.LinkClicked += new LinkLabelLinkClickedEventHandler(OnPickDirClicked);
            Load += new EventHandler(OnFormLoad);
        }

        private void OnFormLoad(object sender, EventArgs e)
        {
            RefreshStatus();
        }

        private void RefreshStatus()
        {
            try
            {
                statusLabel.Text = RegTool.GetStatusText();
            }
            catch (Exception ex)
            {
                statusLabel.Text = "读取状态失败：\r\n" + ex.Message;
            }
        }

        private void OnRefreshClick(object sender, EventArgs e)
        {
            RefreshStatus();
        }

        private void OnBlockClick(object sender, EventArgs e)
        {
            try
            {
                RegTool.Block();
                RefreshStatus();
                MessageBox.Show(this,
                    "已屏蔽 LOL 开机自启。\r\nLOL 启动器今后无法再写入 Client_26。",
                    "成功", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this,
                    "屏蔽失败：\r\n" + ex.Message,
                    "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void OnRestoreClick(object sender, EventArgs e)
        {
            DialogResult r = MessageBox.Show(this,
                "恢复后会移除写入拦截，下次启动 LOL 时会重新添加开机自启项。\r\n确定恢复默认吗？",
                "确认", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (r != DialogResult.Yes) return;
            try
            {
                RegTool.Restore();
                RefreshStatus();
                MessageBox.Show(this,
                    "已恢复默认。\r\n下次启动 LOL 时会重新写入开机自启项。",
                    "完成", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this,
                    "恢复失败：\r\n" + ex.Message,
                    "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void OnCloseClick(object sender, EventArgs e)
        {
            Close();
        }

        private void OnHelpLinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            using (HelpForm f = new HelpForm(Program.LoadHelpText()))
            {
                f.ShowDialog(this);
            }
        }

        private void OnPickDirClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            using (FolderBrowserDialog dlg = new FolderBrowserDialog())
            {
                dlg.Description = "请选择英雄联盟游戏根目录（里面应有 TCLS、Launcher 文件夹）";
                dlg.ShowNewFolderButton = false;
                string source;
                string current = RegTool.DetectGameDir(out source);
                if (!string.IsNullOrEmpty(current)) dlg.SelectedPath = current;
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                string dir = RegTool.NormalizeGameDir(dlg.SelectedPath);
                if (dir == null)
                {
                    MessageBox.Show(this,
                        "所选目录下没有找到 TCLS\\client.exe，请选择英雄联盟游戏根目录。",
                        "目录无效", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                try
                {
                    RegTool.SaveGamePath(dir);
                    RefreshStatus();
                    MessageBox.Show(this, "已保存游戏目录：\r\n" + dir, "已保存",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "保存游戏目录失败：\r\n" + ex.Message, "错误",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }
    }

    internal static class Program
    {
        private const string LogFileName = "lol-autostart-tool.log";

        private static string LogPath()
        {
            return Path.Combine(Path.GetTempPath(), LogFileName);
        }

        internal static string LoadHelpText()
        {
            try
            {
                using (Stream s = typeof(Program).Assembly.GetManifestResourceStream("lol_help.txt"))
                {
                    if (s == null) return "内置说明资源缺失（lol_help.txt）。";
                    using (StreamReader sr = new StreamReader(s, Encoding.UTF8, true))
                    {
                        return sr.ReadToEnd();
                    }
                }
            }
            catch (Exception ex)
            {
                return "读取内置说明失败：" + ex.Message;
            }
        }

        [STAThread]
        private static int Main(string[] args)
        {
            if (args.Length > 0)
            {
                string cmd = args[0].TrimStart('/', '-').ToLowerInvariant();
                try
                {
                    string result;
                    if (cmd == "status")
                    {
                        result = RegTool.GetStatusText();
                    }
                    else if (cmd == "block")
                    {
                        RegTool.Block();
                        result = "[after block]\r\n" + RegTool.GetStatusText();
                    }
                    else if (cmd == "restore")
                    {
                        RegTool.Restore();
                        result = "[after restore]\r\n" + RegTool.GetStatusText();
                    }
                    else if (cmd == "help")
                    {
                        result = LoadHelpText();
                    }
                    else if (cmd == "selftest")
                    {
                        StringBuilder sb = new StringBuilder();
                        sb.AppendLine("== selftest ==");
                        RegTool.Block();
                        sb.AppendLine("[after block]");
                        sb.AppendLine(RegTool.GetStatusText());
                        RegTool.Restore();
                        sb.AppendLine("[after restore]");
                        sb.AppendLine(RegTool.GetStatusText());
                        RegTool.Block();
                        sb.AppendLine("[after block again]");
                        sb.AppendLine(RegTool.GetStatusText());
                        result = sb.ToString();
                    }
                    else
                    {
                        result = "Unknown command: " + args[0] + "\r\nUsage: /status | /block | /restore | /help | /selftest";
                        File.WriteAllText(LogPath(), result, new UTF8Encoding(true));
                        return 2;
                    }
                    File.WriteAllText(LogPath(), result, new UTF8Encoding(true));
                    return 0;
                }
                catch (Exception ex)
                {
                    File.WriteAllText(LogPath(), "ERROR: " + ex, new UTF8Encoding(true));
                    return 1;
                }
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
            return 0;
        }
    }
}
