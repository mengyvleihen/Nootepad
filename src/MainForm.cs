using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Nootepad
{
    public sealed class MainForm : Form
    {
        private sealed class TabEntry
        {
            public DocumentView View;
        }

        private readonly AppConfig _cfg;
        private readonly string[] _startupArgs;
        private MenuStrip _menu;
        private TopToolBar _toolbar;
        private TabStrip _tabs;
        private Panel _pageHost;
        private WelcomeView _welcome;
        private FindPanel _findPanel;
        private StatusBar _statusBar;
        private ContextMenuStrip _editorMenu;
        private readonly List<TabEntry> _entries = new List<TabEntry>();
        private int _activeIndex = -1;
        private int _untitledCounter;
        private readonly Timer _msgTimer;
        private string _message = "";
        private bool _closingFind;
        // 内部测试用：--shot=路径 截图后自动退出
        private string _shotPath;
        private int _shotDelay = 1600;
        private bool _forceClosing;
        private string _shotAction;

        // 查找状态
        private string _searchQuery = "";
        private bool _searchCase;
        private List<SearchMatch> _searchMatches;
        private int _searchIndex = -1;
        private string _lastFindQuery = "";

        // 菜单项
        private ToolStripMenuItem _miNew, _miOpen, _miOpenCompare, _miSave, _miSaveAs, _miSaveAll, _miReload, _miPrint, _miRecentRoot, _miExit;
        private ToolStripMenuItem _miUndo, _miRedo, _miCut, _miCopy, _miPaste, _miDelete, _miSelectAll, _miFind, _miReplace, _miFindNext, _miFindPrev, _miGoTo;
        private ToolStripMenuItem _miWordWrap, _miOverview, _miSyncScroll, _miFont, _miZoomIn, _miZoomOut, _miZoomReset;
        private readonly Dictionary<string, ToolStripMenuItem> _miThemes = new Dictionary<string, ToolStripMenuItem>();
        private ToolStripMenuItem _miRecompare, _miPrevDiff, _miNextDiff, _miSwap, _miIgnoreWs, _miResetSplit, _miCompareSettings;
        private ToolStripMenuItem _miNovelIndentAdd, _miNovelIndentRemove, _miNovelBlankAdd, _miNovelBlankRemove;
        private ToolStripMenuItem _miNovelChapterToArabic, _miNovelChapterToChinese, _miNovelPunctToFull, _miNovelPunctToHalf, _miNovelToolsSettings;
        private readonly List<ToolStripMenuItem> _novelItems = new List<ToolStripMenuItem>();
        private Form _shotDialog;
        private bool _shotPrompted;
        private bool _shotKeepZOrder;
        private readonly Dictionary<string, ToolStripMenuItem> _miEncodings = new Dictionary<string, ToolStripMenuItem>();
        private readonly Dictionary<string, ToolStripMenuItem> _miNewlines = new Dictionary<string, ToolStripMenuItem>();
        private ToolStripMenuItem _miOpenConfigDir, _miOpenExeDir, _miHelp, _miAbout;
        private ToolStripMenuItem _miNextTab, _miPrevTab, _miSwitchPane, _miClosePane;
        // 右键菜单项
        private ToolStripMenuItem _cmUndo, _cmRedo, _cmCut, _cmCopy, _cmPaste, _cmDelete, _cmSelectAll, _cmFind, _cmGoTo, _cmCompareWith, _cmClosePane;
        private ToolStripSeparator _cmStartSep;
        private ToolStripMenuItem _cmSetStart, _cmResetStart;

        // 异步打开：后台线程读盘/解码/建行索引，界面线程只负责把文本装进编辑控件
        private int _openBusy;
        private bool _disposed;
        private readonly Dictionary<string, Task<LoadedFile>> _preloads = new Dictionary<string, Task<LoadedFile>>(StringComparer.OrdinalIgnoreCase);

        public AppConfig Config { get { return _cfg; } }
        public ContextMenuStrip EditorContextMenu { get { return _editorMenu; } }

        public MainForm(string[] startupArgs)
        {
            _startupArgs = startupArgs ?? new string[0];
            foreach (var a in _startupArgs)
            {
                if (a.StartsWith("--shot=", StringComparison.Ordinal)) _shotPath = a.Substring(7).Trim('"');
                else if (a.StartsWith("--shotdelay=", StringComparison.Ordinal)) { int d; if (int.TryParse(a.Substring(12), out d)) _shotDelay = Math.Max(200, d); }
                else if (a.StartsWith("--action=", StringComparison.Ordinal)) _shotAction = a.Substring(9);
            }
            // 在界面初始化之前就让后台线程开始读盘解码，与窗口创建重叠，窗口出现时文本往往已经准备好
            PreloadStartupFiles();
            _cfg = AppConfig.Load();
            Theme.Set(_cfg.ThemeKey);
            Ui.InitDpi();

            _msgTimer = new Timer { Interval = 4000 };
            _msgTimer.Tick += (s, e) =>
            {
                _msgTimer.Stop();
                _message = "";
                UpdateStatus();
            };

            AutoScaleMode = AutoScaleMode.None;
            Font = UiFonts.Get(9f);
            BackColor = Theme.Current.WindowBg;
            ForeColor = Theme.Current.TextPrimary;
            Text = AppConfig.AppName;
            KeyPreview = true;
            AllowDrop = true;
            DoubleBuffered = true;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            InitializeUi();
            BuildMenus();
            BuildEditorContextMenu();
            ApplyTheme();
            ApplyWindowBounds();

            WireWelcome();
            WireControlDrop(this, null);
            WireControlDrop(_welcome, null);
            WireControlDrop(_pageHost, null);

            if (!File.Exists(_cfg.ConfigPath)) _cfg.Save();

            Shown += (s, e) => OnShownStartup();
            FormClosing += OnFormClosingHandler;
            Diag.Log("MainForm ctor end");
        }

        // ==================================================================
        // 界面初始化
        // ==================================================================
        private void InitializeUi()
        {
            _pageHost = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Current.WindowBg };
            _welcome = new WelcomeView { Dock = DockStyle.Fill };
            _pageHost.Controls.Add(_welcome);

            _findPanel = new FindPanel { Dock = DockStyle.Bottom, Visible = false };
            _statusBar = new StatusBar { Dock = DockStyle.Bottom };

            _tabs = new TabStrip { Dock = DockStyle.Top };
            _tabs.TabSelected += idx => ActivateTab(idx);
            _tabs.TabCloseRequested += idx => CloseTabAt(idx);
            _tabs.NewTabRequested += () => NewTab();

            _toolbar = new TopToolBar { Dock = DockStyle.Top };
            _toolbar.Add("new", ToolIcon.New, "新建标签页 (Ctrl+N)");
            _toolbar.Add("open", ToolIcon.Open, "打开文件 (Ctrl+O)，可多选两份直接对比");
            _toolbar.Add("opencompare", ToolIcon.OpenCompare, "打开对比文件 (Ctrl+Shift+O)");
            _toolbar.Add("save", ToolIcon.Save, "保存 (Ctrl+S)");
            _toolbar.Add("saveall", ToolIcon.SaveAll, "全部保存 (Ctrl+Alt+S)");
            _toolbar.AddSeparator();
            _toolbar.Add("print", ToolIcon.Print, "打印 (Ctrl+P)");
            _toolbar.AddSeparator();
            _toolbar.Add("undo", ToolIcon.Undo, "撤销 (Ctrl+Z)");
            _toolbar.Add("redo", ToolIcon.Redo, "重做 (Ctrl+Y)");
            _toolbar.AddSeparator();
            _toolbar.Add("cut", ToolIcon.Cut, "剪切 (Ctrl+X)");
            _toolbar.Add("copy", ToolIcon.Copy, "复制 (Ctrl+C)");
            _toolbar.Add("paste", ToolIcon.Paste, "粘贴 (Ctrl+V)");
            _toolbar.AddSeparator();
            _toolbar.Add("find", ToolIcon.Find, "查找 (Ctrl+F)");
            _toolbar.Add("replace", ToolIcon.Replace, "替换 (Ctrl+H)");
            _toolbar.AddSeparator();
            _toolbar.Add("prevdiff", ToolIcon.PrevDiff, "上一处差异 (Alt+↑)");
            _toolbar.Add("nextdiff", ToolIcon.NextDiff, "下一处差异 (Alt+↓)");
            _toolbar.Add("swap", ToolIcon.Swap, "交换左右文件");
            _toolbar.AddSeparator();
            _toolbar.Add("wrap", ToolIcon.Wrap, "自动换行");
            _toolbar.Add("syncscroll", ToolIcon.SyncScroll, "同步滚动（对比时左右联动）");
            _toolbar.Add("theme", ToolIcon.Theme, "切换主题：明亮 / 护眼 / 深色");
            _toolbar.Add("font", ToolIcon.Font, "选择字体与字号…");
            _toolbar.ItemClicked += OnToolbarItem;

            _menu = new MenuStrip
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                Font = UiFonts.Get(9.5f),
                Padding = new Padding(Ui.Px(6), Ui.Px(3), 0, Ui.Px(3)),
                ShowItemToolTips = false
            };

            // 注意添加顺序：Fill 先加，其次底部（状态栏在查找栏之后加，保证状态栏位于最底部），最后顶部
            Controls.Add(_pageHost);
            Controls.Add(_findPanel);
            Controls.Add(_statusBar);
            Controls.Add(_tabs);
            Controls.Add(_toolbar);
            Controls.Add(_menu);
            MainMenuStrip = _menu;

            _findPanel.QueryChanged += q =>
            {
                if (_closingFind) return;
                _searchQuery = q ?? "";
                if (_searchQuery.Length > 0) _lastFindQuery = _searchQuery;
                RefreshSearch(false, true);
            };
            _findPanel.NavigateRequested += forward => FindNext(forward);
            _findPanel.CaseChanged += () => { _searchCase = _findPanel.CaseSensitive; RefreshSearch(false, true); };
            _findPanel.ReplaceRequested += ReplaceCurrent;
            _findPanel.ReplaceAllRequested += ReplaceAll;
            _findPanel.CloseRequested += CloseFindPanel;
        }

        private void WireWelcome()
        {
            _welcome.OpenFilesRequested += OpenFilesDialog;
            _welcome.OpenCompareRequested += OpenComparePickTwoDialog;
            _welcome.RecentRequested += path => OpenRecent(path);
            _welcome.RecentRemoveRequested += path => RemoveRecent(path);
            _welcome.SetRecent(_cfg.RecentFiles);
        }

        /// <summary>从首页“最近打开”中移除一条记录（右键菜单触发）。</summary>
        private void RemoveRecent(string path)
        {
            if (string.IsNullOrEmpty(path)) return;
            int removed = _cfg.RecentFiles.RemoveAll(p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase));
            if (removed <= 0) return;
            _cfg.Save();
            _welcome.SetRecent(_cfg.RecentFiles);
            string name;
            try { name = Path.GetFileName(path); } catch { name = path; }
            SetTransientMessage("已从最近打开记录中移除：" + name);
        }

        // ==================================================================
        // 菜单构建
        // ==================================================================
        private ToolStripMenuItem Mi(ToolStripMenuItem parent, string text, EventHandler click, Keys shortcut = Keys.None, string shortcutDisplay = null)
        {
            var mi = new ToolStripMenuItem(text);
            if (click != null) mi.Click += click;
            if (shortcut != Keys.None) mi.ShortcutKeys = shortcut;
            if (!string.IsNullOrEmpty(shortcutDisplay)) mi.ShortcutKeyDisplayString = shortcutDisplay;
            if (parent != null) parent.DropDownItems.Add(mi);
            return mi;
        }

        private void BuildMenus()
        {
            // ---------------- 文件 ----------------
            var file = new ToolStripMenuItem("文件(&F)");
            _miNew = Mi(file, "新建标签页", (s, e) => NewTab(), Keys.Control | Keys.N);
            _miOpen = Mi(file, "打开文件…", (s, e) => OpenFilesDialog(), Keys.Control | Keys.O);
            _miOpenCompare = Mi(file, "打开对比文件…", (s, e) => OpenCompareAction(), Keys.Control | Keys.Shift | Keys.O);
            file.DropDownItems.Add(new ToolStripSeparator());
            _miSave = Mi(file, "保存", (s, e) => SaveActivePane(false), Keys.Control | Keys.S);
            _miSaveAs = Mi(file, "另存为…", (s, e) => SaveActivePane(true), Keys.Control | Keys.Shift | Keys.S);
            _miSaveAll = Mi(file, "全部保存", (s, e) => SaveAll(), Keys.Control | Keys.Alt | Keys.S);
            _miReload = Mi(file, "重新加载", (s, e) => ReloadActivePane(), Keys.Control | Keys.R);
            file.DropDownItems.Add(new ToolStripSeparator());
            _miPrint = Mi(file, "打印…", (s, e) => PrintActive(), Keys.Control | Keys.P);
            file.DropDownItems.Add(new ToolStripSeparator());
            _miRecentRoot = new ToolStripMenuItem("最近打开");
            _miRecentRoot.DropDownOpening += (s, e) => BuildRecentMenu();
            file.DropDownItems.Add(_miRecentRoot);
            file.DropDownItems.Add(new ToolStripSeparator());
            _miExit = Mi(file, "退出", (s, e) => Close());
            _menu.Items.Add(file);

            // ---------------- 编辑 ----------------
            var edit = new ToolStripMenuItem("编辑(&E)");
            _miUndo = Mi(edit, "撤销", (s, e) => DoUndo(), Keys.Control | Keys.Z);
            _miRedo = Mi(edit, "重做", (s, e) => DoRedo(), Keys.Control | Keys.Y);
            edit.DropDownItems.Add(new ToolStripSeparator());
            _miCut = Mi(edit, "剪切", (s, e) => DoCut(), Keys.Control | Keys.X);
            _miCopy = Mi(edit, "复制", (s, e) => DoCopy(), Keys.Control | Keys.C);
            _miPaste = Mi(edit, "粘贴", (s, e) => DoPaste(), Keys.Control | Keys.V);
            _miDelete = Mi(edit, "删除", (s, e) => DoDelete(), Keys.None, "Del");
            edit.DropDownItems.Add(new ToolStripSeparator());
            _miSelectAll = Mi(edit, "全选", (s, e) => DoSelectAll(), Keys.Control | Keys.A);
            edit.DropDownItems.Add(new ToolStripSeparator());
            _miFind = Mi(edit, "查找…", (s, e) => ShowFind(false), Keys.Control | Keys.F);
            _miReplace = Mi(edit, "替换…", (s, e) => ShowFind(true), Keys.Control | Keys.H);
            _miFindNext = Mi(edit, "查找下一个", (s, e) => FindNext(true), Keys.F3);
            _miFindPrev = Mi(edit, "查找上一个", (s, e) => FindNext(false), Keys.Shift | Keys.F3);
            edit.DropDownItems.Add(new ToolStripSeparator());
            _miGoTo = Mi(edit, "转到行…", (s, e) => GoToLine(), Keys.Control | Keys.G);
            _menu.Items.Add(edit);

            // ---------------- 查看 ----------------
            var view = new ToolStripMenuItem("查看(&V)");
            _miWordWrap = Mi(view, "自动换行", (s, e) => ToggleWordWrap());
            _miOverview = Mi(view, "显示差异概览条", (s, e) => ToggleOverview());
            _miSyncScroll = Mi(view, "同步滚动（双窗对比时左右联动）", (s, e) => ToggleSyncScroll());
            view.DropDownItems.Add(new ToolStripSeparator());
            _miFont = Mi(view, "字体…", (s, e) => ChooseFont());
            _miZoomIn = Mi(view, "增大字号", (s, e) => ZoomBy(1), Keys.None, "Ctrl++");
            _miZoomOut = Mi(view, "减小字号", (s, e) => ZoomBy(-1), Keys.None, "Ctrl+-");
            _miZoomReset = Mi(view, "重置字号", (s, e) => ResetZoom(), Keys.None, "Ctrl+0");
            view.DropDownItems.Add(new ToolStripSeparator());
            var themeRoot = new ToolStripMenuItem("主题");
            foreach (var tp in Theme.All)
            {
                var key = tp.Key;
                var mi = Mi(themeRoot, tp.DisplayName, (s, e) => SetTheme(key));
                _miThemes[key] = mi;
            }
            view.DropDownItems.Add(themeRoot);
            _menu.Items.Add(view);

            // ---------------- 对比 ----------------
            var cmp = new ToolStripMenuItem("对比(&C)");
            _miRecompare = Mi(cmp, "重新对比", (s, e) => RecompareActive(), Keys.F5);
            _miCompareSettings = Mi(cmp, "对比设置（起点与模糊度）…", (s, e) => ShowCompareSettings());
            cmp.DropDownItems.Add(new ToolStripSeparator());
            _miPrevDiff = Mi(cmp, "上一处差异", (s, e) => NavigateDiff(-1), Keys.Alt | Keys.Up);
            _miNextDiff = Mi(cmp, "下一处差异", (s, e) => NavigateDiff(1), Keys.Alt | Keys.Down);
            cmp.DropDownItems.Add(new ToolStripSeparator());
            _miSwap = Mi(cmp, "交换左右文件", (s, e) => SwapActive());
            _miIgnoreWs = Mi(cmp, "忽略行首尾空白", (s, e) => ToggleIgnoreWhitespace());
            _miResetSplit = Mi(cmp, "重置分栏宽度", (s, e) => { var v = ActiveView; if (v != null) v.ResetSplitRatio(); });
            _menu.Items.Add(cmp);

            // ---------------- 工具 ----------------
            var tools = new ToolStripMenuItem("工具(&T)");
            // 小说校对工具
            var novelRoot = new ToolStripMenuItem("小说校对工具");
            _miNovelIndentAdd = Mi(novelRoot, "添加行首缩进", (s, e) => RunNovelAddIndent());
            _miNovelIndentRemove = Mi(novelRoot, "删除行首缩进", (s, e) => RunNovelRemoveIndent());
            novelRoot.DropDownItems.Add(new ToolStripSeparator());
            _miNovelBlankAdd = Mi(novelRoot, "段间添加空行", (s, e) => RunNovelAddBlankLines());
            _miNovelBlankRemove = Mi(novelRoot, "删除空行（压缩段落）", (s, e) => RunNovelRemoveBlankLines());
            novelRoot.DropDownItems.Add(new ToolStripSeparator());
            _miNovelChapterToArabic = Mi(novelRoot, "章节数字：汉字 → 阿拉伯数字", (s, e) => RunNovelChapterToArabic());
            _miNovelChapterToChinese = Mi(novelRoot, "章节数字：阿拉伯数字 → 汉字", (s, e) => RunNovelChapterToChinese());
            novelRoot.DropDownItems.Add(new ToolStripSeparator());
            _miNovelPunctToFull = Mi(novelRoot, "标点：半角 → 全角", (s, e) => RunNovelPunctToFull());
            _miNovelPunctToHalf = Mi(novelRoot, "符号：全角 → 半角", (s, e) => RunNovelPunctToHalf());
            novelRoot.DropDownItems.Add(new ToolStripSeparator());
            _miNovelToolsSettings = Mi(novelRoot, "校对工具设置（缩进 / 章节识别规则）…", (s, e) => ShowNovelToolsSettings());
            foreach (var mi in new[] { _miNovelIndentAdd, _miNovelIndentRemove, _miNovelBlankAdd, _miNovelBlankRemove,
                _miNovelChapterToArabic, _miNovelChapterToChinese, _miNovelPunctToFull, _miNovelPunctToHalf, _miNovelToolsSettings })
            {
                if (mi != null) _novelItems.Add(mi);
            }
            tools.DropDownItems.Add(novelRoot);
            tools.DropDownItems.Add(new ToolStripSeparator());
            var encRoot = new ToolStripMenuItem("保存编码");
            foreach (var enc in TextEncodingInfo.All)
            {
                var e = enc;
                var mi = Mi(encRoot, e.DisplayName, (s, a) => SetActiveEncoding(e));
                _miEncodings[e.Key] = mi;
            }
            tools.DropDownItems.Add(encRoot);
            var nlRoot = new ToolStripMenuItem("保存换行符");
            string[][] nls = { new[] { "\r\n", "CRLF（Windows，\\r\\n）" }, new[] { "\n", "LF（Linux / macOS，\\n）" }, new[] { "\r", "CR（旧 Mac，\\r）" } };
            foreach (var item in nls)
            {
                string nl = item[0];
                var mi = Mi(nlRoot, item[1], (s, a) => SetActiveNewline(nl));
                _miNewlines[nl] = mi;
            }
            tools.DropDownItems.Add(nlRoot);
            tools.DropDownItems.Add(new ToolStripSeparator());
            _miOpenConfigDir = Mi(tools, "打开配置文件所在位置", (s, e) => OpenConfigLocation(true));
            _miOpenExeDir = Mi(tools, "打开程序所在文件夹", (s, e) => OpenConfigLocation(false));
            _menu.Items.Add(tools);

            // ---------------- 窗口 ----------------
            var win = new ToolStripMenuItem("窗口(&W)");
            _miNextTab = Mi(win, "下一个标签页", (s, e) => SelectRelativeTab(1), Keys.Control | Keys.Tab);
            _miPrevTab = Mi(win, "上一个标签页", (s, e) => SelectRelativeTab(-1), Keys.Control | Keys.Shift | Keys.Tab);
            win.DropDownItems.Add(new ToolStripSeparator());
            _miSwitchPane = Mi(win, "切换到另一窗格", (s, e) => { var v = ActiveView; if (v != null && v.IsCompare) v.SwitchActivePane(); }, Keys.None, "F6");
            _miClosePane = Mi(win, "关闭当前窗格", (s, e) => { var p = ActivePane; if (p != null) ClosePaneRequested(p); });
            win.DropDownItems.Add(new ToolStripSeparator());
            Mi(win, "新建标签页", (s, e) => NewTab(), Keys.None, "Ctrl+N");
            _menu.Items.Add(win);

            // ---------------- 帮助 ----------------
            var help = new ToolStripMenuItem("帮助(&H)");
            _miHelp = Mi(help, "使用说明与快捷键", (s, e) => ShowHelp(), Keys.F1);
            _miAbout = Mi(help, "关于 " + AppConfig.AppName, (s, e) => ShowAbout());
            _menu.Items.Add(help);
        }

        private void BuildRecentMenu()
        {
            _miRecentRoot.DropDownItems.Clear();
            var p = Theme.Current;
            if (_cfg.RecentFiles.Count == 0)
            {
                var none = new ToolStripMenuItem("（暂无最近打开的文件）") { Enabled = false };
                _miRecentRoot.DropDownItems.Add(none);
                return;
            }
            int no = 1;
            foreach (var path in _cfg.RecentFiles.ToList())
            {
                string captured = path;
                string name = "";
                try { name = Path.GetFileName(captured); } catch { name = captured; }
                string text = no + ".  " + name + "    " + captured;
                var mi = new ToolStripMenuItem(text);
                mi.ToolTipText = captured;
                mi.Click += (s, e) => OpenRecent(captured);
                _miRecentRoot.DropDownItems.Add(mi);
                no++;
            }
            _miRecentRoot.DropDownItems.Add(new ToolStripSeparator());
            var clear = new ToolStripMenuItem("清除最近记录");
            clear.Click += (s, e) =>
            {
                _cfg.RecentFiles.Clear(); _cfg.Save();
                _welcome.SetRecent(_cfg.RecentFiles);
                SetTransientMessage("已清除最近打开记录");
            };
            _miRecentRoot.DropDownItems.Add(clear);
        }

        private ToolStripMenuItem Cm(ContextMenuStrip menu, string text, Action action, string shortcutDisplay = null)
        {
            var mi = new ToolStripMenuItem(text);
            if (shortcutDisplay != null) mi.ShortcutKeyDisplayString = shortcutDisplay;
            mi.Click += (s, e) => action();
            menu.Items.Add(mi);
            return mi;
        }

        private void BuildEditorContextMenu()
        {
            _editorMenu = new ContextMenuStrip { Font = UiFonts.Get(9.5f), ShowImageMargin = false };
            _cmUndo = Cm(_editorMenu, "撤销", DoUndo, "Ctrl+Z");
            _cmRedo = Cm(_editorMenu, "重做", DoRedo, "Ctrl+Y");
            _editorMenu.Items.Add(new ToolStripSeparator());
            _cmCut = Cm(_editorMenu, "剪切", DoCut, "Ctrl+X");
            _cmCopy = Cm(_editorMenu, "复制", DoCopy, "Ctrl+C");
            _cmPaste = Cm(_editorMenu, "粘贴", DoPaste, "Ctrl+V");
            _cmDelete = Cm(_editorMenu, "删除", DoDelete, "Del");
            _editorMenu.Items.Add(new ToolStripSeparator());
            _cmSelectAll = Cm(_editorMenu, "全选", DoSelectAll, "Ctrl+A");
            _editorMenu.Items.Add(new ToolStripSeparator());
            _cmFind = Cm(_editorMenu, "查找…", () => ShowFind(false), "Ctrl+F");
            _cmGoTo = Cm(_editorMenu, "转到行…", GoToLine, "Ctrl+G");
            _editorMenu.Items.Add(new ToolStripSeparator());
            _cmCompareWith = Cm(_editorMenu, "与当前文件对比（打开对比文件）…", OpenSecondFileDialog, "Ctrl+Shift+O");
            _cmClosePane = Cm(_editorMenu, "关闭当前窗格", () => { var p = ActivePane; if (p != null) ClosePaneRequested(p); });
            _cmStartSep = new ToolStripSeparator();
            _editorMenu.Items.Add(_cmStartSep);
            _cmSetStart = Cm(_editorMenu, "设为对比起始点（当前行）", SetCompareStartFromCaret);
            _cmResetStart = Cm(_editorMenu, "取消对比起始点（恢复从第 1 行对比）", ResetCompareStartFromCaret);
            _editorMenu.Opening += (s, e) =>
            {
                UpdateEditorContextMenuState();
                ApplyDropDownTheme(_editorMenu);
            };
        }

        /// <summary>刷新编辑器右键菜单状态（按当前活动窗格与光标行动态显示“对比起始点”项）。</summary>
        private void UpdateEditorContextMenuState()
        {
            if (_editorMenu == null) return;
            var pane = ActivePane;
            var view = ActiveView;
            bool has = pane != null;
            var rtb = has ? pane.Editor : null;
            _cmUndo.Enabled = has && rtb.CanUndo;
            _cmRedo.Enabled = has && rtb.CanRedo;
            bool sel = has && rtb.SelectionLength > 0;
            _cmCut.Enabled = sel; _cmCopy.Enabled = sel; _cmDelete.Enabled = sel;
            _cmPaste.Enabled = has && ClipboardHasText();
            _cmSelectAll.Enabled = has;
            _cmFind.Enabled = has; _cmGoTo.Enabled = has;
            _cmCompareWith.Visible = has && view != null && !view.IsCompare;
            _cmClosePane.Enabled = has;
            bool cmp = has && view != null && view.IsCompare;
            _cmStartSep.Visible = cmp;
            _cmSetStart.Visible = cmp;
            _cmResetStart.Visible = cmp;
            if (cmp)
            {
                int line, col;
                pane.GetCaretLineCol(out line, out col);
                bool isLeft = pane == view.Left;
                int cur = isLeft ? view.LeftStartLine : view.RightStartLine;
                _cmSetStart.Text = "设为" + (isLeft ? "左" : "右") + "窗格对比起始点（第 " + (line + 1) + " 行）";
                _cmSetStart.Enabled = true;
                _cmResetStart.Text = "取消" + (isLeft ? "左" : "右") + "窗格的对比起始点（当前起点第 " + (cur + 1) + " 行）";
                _cmResetStart.Enabled = cur > 0;
            }
        }

        /// <summary>右键菜单：把光标所在行设为当前窗格的对比起始行（双窗对比时对左/右窗格分别生效）。</summary>
        private void SetCompareStartFromCaret()
        {
            var view = ActiveView;
            var pane = ActivePane;
            if (view == null || pane == null || !view.IsCompare) return;
            int line, col;
            pane.GetCaretLineCol(out line, out col);
            view.SetPaneCompareStart(pane, line);
            UpdateStatusAndUi();
        }

        /// <summary>右键菜单：取消当前窗格的对比起始点，恢复从第 1 行开始对比。</summary>
        private void ResetCompareStartFromCaret()
        {
            var view = ActiveView;
            var pane = ActivePane;
            if (view == null || pane == null || !view.IsCompare) return;
            view.SetPaneCompareStart(pane, 0);
            UpdateStatusAndUi();
        }

        // ==================================================================
        // 主题与窗口
        // ==================================================================
        private void ApplyTheme()
        {
            var p = Theme.Current;
            BackColor = p.WindowBg;
            ForeColor = p.TextPrimary;
            _toolbar.ApplyTheme();
            _tabs.ApplyTheme();
            _findPanel.ApplyTheme();
            _statusBar.ApplyTheme();
            _welcome.ApplyTheme();
            ApplyMenuTheme(_menu);
            ApplyDropDownTheme(_editorMenu);
            foreach (var e in _entries) e.View.ApplyTheme();
            UpdateStatusAndUi();
            Invalidate(true);
        }

        private static void ApplyMenuTheme(MenuStrip menu)
        {
            var p = Theme.Current;
            menu.BackColor = p.MenuBg; menu.ForeColor = p.TextPrimary;
            menu.Renderer = new ThemeMenuRenderer();
            foreach (ToolStripItem it in menu.Items)
            {
                it.ForeColor = p.TextPrimary;
                var mi = it as ToolStripMenuItem;
                if (mi != null && mi.HasDropDownItems)
                {
                    ApplyDropDownTheme(mi.DropDown);
                    mi.DropDownOpening -= MenuDropDownOpening;
                    mi.DropDownOpening += MenuDropDownOpening;
                }
            }
        }

        private static void MenuDropDownOpening(object sender, EventArgs e)
        {
            var mi = sender as ToolStripMenuItem;
            if (mi != null && mi.HasDropDownItems) ApplyDropDownTheme(mi.DropDown);
        }

        private static void ApplyDropDownTheme(ToolStripDropDown dd)
        {
            var p = Theme.Current;
            dd.BackColor = p.MenuBg; dd.ForeColor = p.TextPrimary;
            dd.Renderer = new ThemeMenuRenderer();
            foreach (ToolStripItem it in dd.Items)
            {
                it.ForeColor = p.TextPrimary;
                var mi = it as ToolStripMenuItem;
                if (mi != null && mi.HasDropDownItems) ApplyDropDownTheme(mi.DropDown);
            }
        }

        private void SetTheme(string key)
        {
            if (_cfg.ThemeKey == key && Theme.Current.Key == key) return;
            _cfg.ThemeKey = key;
            Theme.Set(key);
            _cfg.Save();
            ApplyTheme();
            SetTransientMessage("主题已切换为“" + Theme.Current.DisplayName + "”");
        }

        private void CycleTheme()
        {
            string[] order = { "light", "eye", "dark" };
            int idx = Array.IndexOf(order, Theme.Current.Key);
            SetTheme(order[(idx + 1) % order.Length]);
        }

        private void ApplyWindowBounds()
        {
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            int minW = Math.Min(Ui.Px(900), wa.Width), minH = Math.Min(Ui.Px(600), wa.Height);
            MinimumSize = new Size(minW, minH);
            int w = Math.Max(minW, Math.Min(_cfg.WindowWidth, Math.Max(minW, wa.Width)));
            int h = Math.Max(minH, Math.Min(_cfg.WindowHeight, Math.Max(minH, wa.Height)));
            Rectangle r;
            if (_cfg.WindowX != int.MinValue && _cfg.WindowY != int.MinValue)
            {
                var candidate = new Rectangle(_cfg.WindowX, _cfg.WindowY, w, h);
                if (IsVisibleOnAnyScreen(candidate)) r = candidate;
                else r = new Rectangle(wa.Left + (wa.Width - w) / 2, wa.Top + (wa.Height - h) / 2, w, h);
            }
            else
            {
                r = new Rectangle(wa.Left + (wa.Width - w) / 2, wa.Top + (wa.Height - h) / 2, w, h);
            }
            StartPosition = FormStartPosition.Manual;
            Bounds = r;
            if (_cfg.Maximized) WindowState = FormWindowState.Maximized;
        }

        private static bool IsVisibleOnAnyScreen(Rectangle r)
        {
            foreach (var s in Screen.AllScreens)
            {
                var inter = Rectangle.Intersect(s.WorkingArea, r);
                if (inter.Width >= 140 && inter.Height >= 90) return true;
            }
            return false;
        }

        private void SaveWindowState()
        {
            if (WindowState == FormWindowState.Normal)
            {
                _cfg.Maximized = false;
                _cfg.WindowX = Bounds.X; _cfg.WindowY = Bounds.Y;
                _cfg.WindowWidth = Bounds.Width; _cfg.WindowHeight = Bounds.Height;
            }
            else if (WindowState == FormWindowState.Maximized)
            {
                _cfg.Maximized = true;
                var rb = RestoreBounds;
                if (rb.Width > 0 && rb.Height > 0)
                {
                    _cfg.WindowX = rb.X; _cfg.WindowY = rb.Y;
                    _cfg.WindowWidth = rb.Width; _cfg.WindowHeight = rb.Height;
                }
            }
        }

        // ==================================================================
        // 标签页与视图管理
        // ==================================================================
        private TabEntry ActiveEntry { get { return _activeIndex >= 0 && _activeIndex < _entries.Count ? _entries[_activeIndex] : null; } }
        private DocumentView ActiveView { get { var e = ActiveEntry; return e == null ? null : e.View; } }
        private EditorPane ActivePane { get { var v = ActiveView; return v == null ? null : v.ActivePane; } }

        private void AddTab(DocumentView view, bool activate)
        {
            view.Dock = DockStyle.Fill;
            view.Visible = false;
            _entries.Add(new TabEntry { View = view });
            _pageHost.Controls.Add(view);
            SetupViewDropTargets(view);
            if (activate) ActivateTab(_entries.Count - 1);
            else RefreshTabStrip();
        }

        private void ReplaceActiveView(DocumentView newView)
        {
            if (_activeIndex < 0 || _activeIndex >= _entries.Count)
            {
                AddTab(newView, true);
                return;
            }
            var old = _entries[_activeIndex].View;
            newView.Dock = DockStyle.Fill;
            newView.Visible = false;
            _pageHost.Controls.Remove(old);
            old.Dispose();
            _entries[_activeIndex] = new TabEntry { View = newView };
            _pageHost.Controls.Add(newView);
            SetupViewDropTargets(newView);
            ActivateTab(_activeIndex);
        }

        private bool CanReuseActivePristine()
        {
            var v = ActiveView;
            if (v == null || v.IsCompare) return false;
            var d = v.Left.Doc;
            return string.IsNullOrEmpty(d.FilePath) && !d.IsModified && v.Left.Editor.TextLength == 0;
        }

        private void NewTab()
        {
            var doc = TextDocument.NewUntitled("未命名-" + (++_untitledCounter));
            var view = new DocumentView(this, doc, "", false);
            AddTab(view, true);
            SetTransientMessage("已新建空白标签页");
        }

        private void ActivateTab(int index)
        {
            if (index < 0 || index >= _entries.Count)
            {
                _activeIndex = -1;
                ShowWelcome();
                return;
            }
            _activeIndex = index;
            _welcome.Visible = false;
            for (int i = 0; i < _entries.Count; i++)
            {
                var v = _entries[i].View;
                v.Visible = i == index;
            }
            _entries[index].View.BringToFront();
            ClearInactiveSearchMarks(ActivePane);
            RefreshTabStrip();
            if (_findPanel.Visible) RefreshSearch(false, false);
            UpdateStatusAndUi();
            var pane = ActivePane;
            if (pane != null) pane.FocusEditor();
        }

        private void ShowWelcome()
        {
            _activeIndex = -1;
            foreach (var en in _entries) en.View.Visible = false;
            _welcome.SetRecent(_cfg.RecentFiles);
            _welcome.Visible = true;
            _welcome.BringToFront();
            RefreshTabStrip();
            UpdateStatusAndUi();
        }

        private void RefreshTabStrip()
        {
            var list = new List<TabInfo>();
            foreach (var en in _entries)
            {
                var v = en.View;
                string tip = v.IsCompare
                    ? v.Left.Doc.TitlePath + "   ↔   " + v.Right.Doc.TitlePath
                    : v.Left.Doc.TitlePath;
                list.Add(new TabInfo { Title = v.BuildTitle(), Tooltip = tip, IsCompare = v.IsCompare, IsModified = v.IsModified });
            }
            _tabs.SetTabs(list, _activeIndex);
            UpdateWindowTitle();
        }

        private void UpdateWindowTitle()
        {
            var v = ActiveView;
            if (v == null) { Text = AppConfig.AppName; return; }
            string t = v.IsCompare ? v.Left.Doc.DisplayName + " ↔ " + v.Right.Doc.DisplayName : v.Left.Doc.DisplayName;
            Text = t + " - " + AppConfig.AppName;
        }

        private void SelectRelativeTab(int delta)
        {
            if (_entries.Count <= 1) return;
            int n = _entries.Count;
            int idx = ((_activeIndex + delta) % n + n) % n;
            ActivateTab(idx);
        }

        private int IndexOfView(DocumentView view)
        {
            for (int i = 0; i < _entries.Count; i++) if (_entries[i].View == view) return i;
            return -1;
        }

        private void RemoveTabAt(int index)
        {
            if (index < 0 || index >= _entries.Count) return;
            int oldActive = _activeIndex;
            var view = _entries[index].View;
            _entries.RemoveAt(index);
            _pageHost.Controls.Remove(view);
            view.Dispose();
            if (_entries.Count == 0)
            {
                _activeIndex = -1;
                ShowWelcome();
                return;
            }
            if (index < oldActive) _activeIndex = oldActive - 1;
            else if (index == oldActive) _activeIndex = Math.Min(oldActive, _entries.Count - 1);
            else _activeIndex = oldActive;
            ActivateTab(_activeIndex);
        }

        private void CloseTabAt(int index)
        {
            if (index < 0 || index >= _entries.Count) return;
            var view = _entries[index].View;
            if (!ConfirmClosePanes(new[] { view.Left, view.Right }.Where(p => p != null).ToArray())) return;
            RemoveTabAt(index);
        }

        private bool ConfirmClosePanes(EditorPane[] panes)
        {
            foreach (var pane in panes)
            {
                if (pane == null || pane.Doc == null || !pane.Doc.IsModified) continue;
                var r = MessageBox.Show(this, "「" + pane.Doc.DisplayName + "」已修改，是否保存？", AppConfig.AppName, MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
                if (r == DialogResult.Cancel) return false;
                if (r == DialogResult.Yes)
                {
                    if (!SavePane(pane, false)) return false;
                }
            }
            return true;
        }

        public void ClosePaneRequested(EditorPane pane)
        {
            if (pane == null) return;
            var view = pane.OwnerView;
            if (view == null || IndexOfView(view) < 0) return;
            if (!view.IsCompare)
            {
                CloseTabAt(IndexOfView(view));
                return;
            }
            if (!ConfirmClosePanes(new[] { pane })) return;
            view.RemovePane(pane);
            // 剩余窗格成为单窗格，焦点交还给它
            if (ActiveView == view && ActivePane != null) ActivePane.FocusEditor();
        }

        // ==================================================================
        // 协作回调（DocumentView / EditorPane 调用）
        // ==================================================================
        public void SetActivePane(EditorPane pane)
        {
            if (pane == null) return;
            var view = pane.OwnerView;
            if (view == null || IndexOfView(view) < 0) return;
            view.SetActivePane(pane);
        }

        public void OnPaneEdited(EditorPane pane)
        {
            UpdateUiState();
        }

        public void OnPaneTextChanged(DocumentView view, EditorPane pane)
        {
            if (view == ActiveView)
            {
                RefreshTabStrip();
                if (_findPanel.Visible) RefreshSearch(true, false);
                UpdateStatusAndUi();
            }
            else
            {
                RefreshTabStrip();
            }
        }

        public void OnDiffPendingChanged(DocumentView view)
        {
            if (view == ActiveView) UpdateStatusAndUi();
        }

        public void OnDiffApplied(DocumentView view)
        {
            if (view == ActiveView)
            {
                ClearInactiveSearchMarks(ActivePane);
                UpdateStatusAndUi();
                var d = view.Diff;
                if (d != null)
                {
                    string msg = d.Identical ? "对比完成：两份文件内容一致" : "对比完成：共 " + d.Hunks.Count + " 处差异";
                    if (d.StartLeftLine > 0 || d.StartRightLine > 0)
                        msg += "（起点：左第 " + (d.StartLeftLine + 1) + " 行 / 右第 " + (d.StartRightLine + 1) + " 行）";
                    if (_cfg.DiffFuzziness != 50) msg += "（模糊度 " + _cfg.DiffFuzziness + "）";
                    SetTransientMessage(msg, 3000);
                }
            }
        }

        public void OnDiffFailed(DocumentView view, Exception ex)
        {
            if (view == ActiveView)
            {
                UpdateStatusAndUi();
                SetTransientMessage("对比失败：" + ex.Message, 6000);
            }
        }

        public void OnHunkNavigated(DocumentView view, int index)
        {
            if (view != ActiveView || view.Diff == null) return;
            var h = view.Diff.Hunks[index];
            UpdateStatusAndUi();
            string msg = "差异 " + (index + 1) + " / " + view.Diff.Hunks.Count + " · " + h.KindLabel + " · 左第 " + (h.LeftStart + 1) + " 行 / 右第 " + (h.RightStart + 1) + " 行";
            SetTransientMessage(msg, 5000);
        }

        public void OnActivePaneChanged()
        {
            ClearInactiveSearchMarks(ActivePane);
            if (ActiveView != null && _findPanel.Visible) RefreshSearch(false, false);
            UpdateStatusAndUi();
        }

        public void OnViewStructureChanged(DocumentView view)
        {
            if (view == ActiveView)
            {
                ClearInactiveSearchMarks(ActivePane);
                if (_findPanel.Visible) RefreshSearch(false, false);
            }
            RefreshTabStrip();
            UpdateStatusAndUi();
            if (view == ActiveView && ActivePane != null) ActivePane.FocusEditor();
        }

        public void OnPanesSwapped(DocumentView view)
        {
            if (view == ActiveView)
            {
                if (_findPanel.Visible) RefreshSearch(false, false);
                else ClearInactiveSearchMarks(ActivePane);
            }
            RefreshTabStrip();
            UpdateStatusAndUi();
            if (view == ActiveView && ActivePane != null) ActivePane.FocusEditor();
        }

        public void SetTransientMessage(string msg, int ms = 3500)
        {
            _message = msg ?? "";
            _msgTimer.Stop();
            if (ms > 0) { _msgTimer.Interval = ms; _msgTimer.Start(); }
            UpdateStatus();
        }

        // ==================================================================
        // 状态栏与界面状态
        // ==================================================================
        public void UpdateStatusAndUi()
        {
            UpdateStatus();
            UpdateUiState();
        }

        private void UpdateStatus()
        {
            var v = ActiveView;
            var pane = ActivePane;
            if (v == null || pane == null)
            {
                _statusBar.HasDocument = false;
                _statusBar.CompareMode = false;
                _statusBar.DiffValid = false;
                _statusBar.DiffPending = false;
                _statusBar.Message = "";
                _statusBar.Invalidate();
                return;
            }
            int line, col;
            pane.GetCaretLineCol(out line, out col);
            _statusBar.HasDocument = true;
            _statusBar.CaretText = "行 " + (line + 1) + "，列 " + (col + 1);
            _statusBar.StatsText = pane.StatsText;
            _statusBar.EncodingText = pane.Doc.Encoding.DisplayName;
            _statusBar.NewlineText = TextFileIO.NewlineDisplay(pane.Doc.Newline);
            _statusBar.Message = _message;
            _statusBar.CompareMode = v.IsCompare;
            if (v.IsCompare)
            {
                _statusBar.DiffPending = v.DiffPending;
                var d = v.Diff;
                _statusBar.DiffValid = d != null;
                if (d != null)
                {
                    _statusBar.DiffIdentical = d.Identical;
                    _statusBar.DiffLeft = d.LeftOnlyLines;
                    _statusBar.DiffRight = d.RightOnlyLines;
                    _statusBar.DiffModified = d.ModifiedLines;
                    _statusBar.DiffHunks = d.Hunks.Count;
                }
            }
            else
            {
                _statusBar.DiffValid = false;
                _statusBar.DiffPending = false;
            }
            _statusBar.Invalidate();
        }

        private bool ClipboardHasText()
        {
            try { return Clipboard.ContainsText(); }
            catch { return false; }
        }

        private void UpdateUiState()
        {
            if (_menu == null) return;
            var view = ActiveView;
            var pane = ActivePane;
            bool hasDoc = pane != null;
            bool compare = view != null && view.IsCompare;
            bool dirtyAny = false;
            foreach (var en in _entries) if (en.View.IsModified) { dirtyAny = true; break; }
            var focusInput = _findPanel.Visible ? _findPanel.ActiveInput : null;
            bool inInput = focusInput != null;
            var rtb = hasDoc ? pane.Editor : null;
            bool sel = hasDoc && rtb.SelectionLength > 0;
            bool canUndo = hasDoc && rtb.CanUndo;
            bool canRedo = hasDoc && rtb.CanRedo;
            bool canUndoUi = inInput ? focusInput.CanUndo : canUndo;
            bool canRedoUi = inInput ? false : canRedo;
            bool selUi = inInput ? focusInput.SelectionLength > 0 : sel;
            bool clip = ClipboardHasText();
            bool hasDiff = compare && view.Diff != null && view.Diff.Hunks.Count > 0 && !view.DiffPending;
            bool canCompareOps = compare && view.Diff != null && !view.DiffPending;

            _miNew.Enabled = true;
            _miOpen.Enabled = true; _miOpenCompare.Enabled = true;
            _miSave.Enabled = hasDoc && pane.Doc.IsModified;
            _miSaveAs.Enabled = hasDoc;
            _miSaveAll.Enabled = dirtyAny;
            _miReload.Enabled = hasDoc && !string.IsNullOrEmpty(pane.Doc.FilePath);
            _miPrint.Enabled = hasDoc;
            _miRecentRoot.Enabled = true;

            _miUndo.Enabled = hasDoc && canUndoUi;
            _miRedo.Enabled = hasDoc && canRedoUi;
            _miCut.Enabled = hasDoc && selUi;
            _miCopy.Enabled = hasDoc && selUi;
            _miPaste.Enabled = hasDoc && clip;
            _miDelete.Enabled = hasDoc && selUi;
            _miSelectAll.Enabled = hasDoc;
            _miFind.Enabled = hasDoc; _miReplace.Enabled = hasDoc;
            _miFindNext.Enabled = hasDoc || _findPanel.Visible;
            _miFindPrev.Enabled = hasDoc || _findPanel.Visible;
            _miGoTo.Enabled = hasDoc;

            _miWordWrap.Checked = _cfg.WordWrap;
            _miOverview.Checked = _cfg.ShowOverview;
            _miSyncScroll.Checked = _cfg.SyncScroll;
            _miSyncScroll.Enabled = compare;
            _miFont.Enabled = true;
            _miZoomIn.Enabled = true; _miZoomOut.Enabled = true; _miZoomReset.Enabled = true;
            foreach (var kv in _miThemes) kv.Value.Checked = kv.Key == Theme.Current.Key;

            _miRecompare.Enabled = compare;
            _miCompareSettings.Enabled = compare;
            _miPrevDiff.Enabled = hasDiff;
            _miNextDiff.Enabled = hasDiff;
            _miSwap.Enabled = compare;
            _miIgnoreWs.Enabled = compare;
            _miIgnoreWs.Checked = _cfg.IgnoreWhitespace;
            _miResetSplit.Enabled = compare;

            foreach (var mi in _novelItems) mi.Enabled = hasDoc;

            foreach (var kv in _miEncodings)
            {
                kv.Value.Enabled = hasDoc;
                kv.Value.Checked = hasDoc && pane.Doc.Encoding.Key == kv.Key;
            }
            foreach (var kv in _miNewlines)
            {
                kv.Value.Enabled = hasDoc;
                kv.Value.Checked = hasDoc && pane.Doc.Newline == kv.Key;
            }
            _miOpenConfigDir.Enabled = true; _miOpenExeDir.Enabled = true;
            _miNextTab.Enabled = _entries.Count > 1; _miPrevTab.Enabled = _entries.Count > 1;
            _miSwitchPane.Enabled = compare;
            _miClosePane.Enabled = hasDoc;

            _toolbar.SetState("save", hasDoc && pane.Doc.IsModified);
            _toolbar.SetState("saveall", dirtyAny);
            _toolbar.SetState("print", hasDoc);
            _toolbar.SetState("undo", hasDoc && !inInput && canUndo);
            _toolbar.SetState("redo", hasDoc && !inInput && canRedo);
            _toolbar.SetState("cut", hasDoc && !inInput && sel);
            _toolbar.SetState("copy", hasDoc && !inInput && sel);
            _toolbar.SetState("paste", hasDoc && !inInput && clip);
            _toolbar.SetState("find", hasDoc);
            _toolbar.SetState("replace", hasDoc);
            _toolbar.SetState("prevdiff", hasDiff);
            _toolbar.SetState("nextdiff", hasDiff);
            _toolbar.SetState("swap", compare);
            _toolbar.SetState("wrap", true, _cfg.WordWrap);
            _toolbar.SetState("syncscroll", compare, _cfg.SyncScroll);
            _toolbar.SetState("theme", true);
            _toolbar.SetState("font", true);
            _toolbar.SetState("new", true);
            _toolbar.SetState("open", true);
            _toolbar.SetState("opencompare", true);
        }

        // ==================================================================
        // 工具栏
        // ==================================================================
        private void OnToolbarItem(string id)
        {
            switch (id)
            {
                case "new": NewTab(); break;
                case "open": OpenFilesDialog(); break;
                case "opencompare": OpenCompareAction(); break;
                case "save": SaveActivePane(false); break;
                case "saveall": SaveAll(); break;
                case "print": PrintActive(); break;
                case "undo": DoUndo(); break;
                case "redo": DoRedo(); break;
                case "cut": DoCut(); break;
                case "copy": DoCopy(); break;
                case "paste": DoPaste(); break;
                case "find": ShowFind(false); break;
                case "replace": ShowFind(true); break;
                case "prevdiff": NavigateDiff(-1); break;
                case "nextdiff": NavigateDiff(1); break;
                case "swap": SwapActive(); break;
                case "wrap": ToggleWordWrap(); break;
                case "syncscroll": ToggleSyncScroll(); break;
                case "theme": CycleTheme(); break;
                case "font": ChooseFont(); break;
            }
        }

        // ==================================================================
        // 打开文件
        // ==================================================================
        private List<string> ExtractStartupFiles()
        {
            var files = new List<string>();
            if (_startupArgs == null) return files;
            foreach (var a in _startupArgs)
            {
                if (string.IsNullOrWhiteSpace(a)) continue;
                string t = a.Trim().Trim('"');
                if (t.StartsWith("--", StringComparison.Ordinal)) continue;
                files.Add(t);
            }
            return files;
        }

        private void OnShownStartup()
        {
            Diag.Log("OnShownStartup args=" + (_startupArgs == null ? 0 : _startupArgs.Length));
            var files = ExtractStartupFiles();
            if (files.Count == 0)
            {
                StartShotIfNeeded();
                return;
            }
            RunStartupOpen(files);
        }

        private async void RunStartupOpen(List<string> files)
        {
            try
            {
                if (files.Count >= 2) await OpenCompareFiles(files[0], files[1]);
                else await OpenSingleFileAsNewTab(files[0]);
            }
            catch (Exception ex)
            {
                try { MessageBox.Show(this, "打开文件时出错：" + ex.Message, AppConfig.AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning); } catch { }
            }
            StartShotIfNeeded();
        }

        private void StartShotIfNeeded()
        {
            if (string.IsNullOrEmpty(_shotPath)) return;
            if (!string.IsNullOrEmpty(_shotAction))
            {
                // 等首次对比完成后再执行动作，保证“跳转差异/查找”等状态真实
                int waited = 0;
                var at = new Timer { Interval = 200 };
                at.Tick += (s, e) =>
                {
                    var act = ActiveView;
                    bool pending = _openBusy > 0 || (act != null && act.IsCompare && (act.DiffPending || act.Diff == null));
                    if (pending && waited < 30000) { waited += at.Interval; return; }
                    at.Stop(); at.Dispose();
                    RunShotAction();
                };
                at.Start();
            }
            var t = new Timer { Interval = _shotDelay };
            t.Tick += (s, e) =>
            {
                if (_openBusy > 0 && _shotWait < 30000)
                {
                    _shotWait += t.Interval;
                    t.Interval = 150;
                    return; // 异步打开/后台对比尚未完成，稍后再截图
                }
                t.Stop(); t.Dispose();
                TakeShot();
                if (_shotPrompted || _shotKeepZOrder) { try { Environment.Exit(0); } catch { } return; }
                _forceClosing = true;
                Close();
            };
            t.Start();
        }

        private int _shotWait;

        private void RunShotAction()
        {
            try
            {
                if (_shotAction == "find") ShowFind(false);
                else if (_shotAction == "replace") ShowFind(true);
                else if (_shotAction == "hunk") { var v = ActiveView; if (v != null && v.IsCompare) v.NavigateDiff(1); }
                else if (_shotAction == "help") ShowHelp();
                else if (_shotAction == "about") ShowAbout();
                else if (_shotAction == "welcomemenu")
                {
                    _shotKeepZOrder = true;
                    _welcome.SimulateRecentContextMenu();
                }
                else if (_shotAction == "welcomeremove")
                {
                    if (_cfg.RecentFiles.Count > 0) RemoveRecent(_cfg.RecentFiles[0]);
                }
                else if (_shotAction == "newtab") NewTab();
                else if (_shotAction == "swap") SwapActive();
                else if (_shotAction == "novelindent") RunNovelAddIndent();
                else if (_shotAction == "novelblank") RunNovelAddBlankLines();
                else if (_shotAction == "noveltoolsbothapply")
                {
                    ApplyNovelOp("添加行首缩进", true, t => NovelTools.AddIndent(t, _cfg.IndentText, _cfg.ChapterPattern, _cfg.IndentSkipChapter), true);
                }
                else if (_shotAction == "startmenu")
                {
                    var v = ActiveView;
                    if (v != null && v.IsCompare && v.Right != null)
                    {
                        // 在右窗格第 20 行附近弹出真实右键菜单，验证“设为右窗格对比起始点”菜单项
                        v.SetActivePane(v.Right);
                        v.Right.FocusEditor();
                        int target = Math.Min(19, v.Right.LineCount - 1);
                        v.Right.SelectRange(v.Right.LineStart(target), 0);
                        v.Right.ScrollFirstVisiblePhysicalRow(Math.Max(0, v.Right.PhysicalRowOfLogicalLine(target) - 4));
                        UpdateEditorContextMenuState();
                        TopMost = true;
                        BringToFront();
                        Activate();
                        _shotKeepZOrder = true;
                        _editorMenu.Show(v.Right, new Point(Ui.Px(120), Ui.Px(150)));
                    }
                }
                else if (_shotAction == "startleft" || _shotAction == "startright")
                {
                    var v = ActiveView;
                    if (v != null && v.IsCompare)
                    {
                        var pane = _shotAction == "startleft" ? v.Left : v.Right;
                        v.SetActivePane(pane);
                        pane.FocusEditor();
                        int target = Math.Min(24, pane.LineCount - 1);
                        pane.SelectRange(pane.LineStart(target), 0);
                        UpdateEditorContextMenuState();
                        if (_cmSetStart.Enabled) _cmSetStart.PerformClick();
                    }
                }
                else if (_shotAction == "startreset")
                {
                    var v = ActiveView;
                    if (v != null && v.IsCompare && v.Right != null)
                    {
                        // 先把右窗格设为第 25 行起点，再通过右键菜单“取消对比起始点”恢复
                        v.SetActivePane(v.Right);
                        int target = Math.Min(24, v.Right.LineCount - 1);
                        v.Right.SelectRange(v.Right.LineStart(target), 0);
                        UpdateEditorContextMenuState();
                        if (_cmSetStart.Enabled) _cmSetStart.PerformClick();
                        UpdateEditorContextMenuState();
                        if (_cmResetStart.Enabled) _cmResetStart.PerformClick();
                    }
                }
                else if (_shotAction == "scrolltest")
                {
                    var v = ActiveView;
                    if (v != null && v.IsCompare && v.Right != null) RunScrollAlignmentTest(v);
                }
                else if (_shotAction == "startscrolltest")
                {
                    // 左右窗格分别设置不同的对比起始点，重新对比完成后再上下滚动，验证仍逐行对齐
                    var v = ActiveView;
                    if (v != null && v.IsCompare && v.Right != null)
                    {
                        v.SetPaneCompareStart(v.Left, Math.Min(11, v.Left.LineCount - 1));
                        v.SetPaneCompareStart(v.Right, Math.Min(14, v.Right.LineCount - 1));
                        var tm = new Timer { Interval = 800 };
                        tm.Tick += (s, e) =>
                        {
                            tm.Stop();
                            tm.Dispose();
                            if (!v.IsDisposed && v.Right != null && !v.DiffPending) RunScrollAlignmentTest(v);
                        };
                        tm.Start();
                    }
                }
                else if (_shotAction == "wheeltest")
                {
                    var v = ActiveView;
                    if (v != null && v.IsCompare && v.Right != null) RunWheelTest(v);
                }
                else if (_shotAction == "noveltoolssettings")
                {
                    ShowShotDialog(new NovelToolsDialog(_cfg.IndentText, _cfg.IndentSkipChapter, _cfg.ChapterPattern, _cfg.ChapterNumDigitStyle));
                }
                else if (_shotAction == "comparesettings")
                {
                    var v = ActiveView;
                    if (v != null && v.IsCompare)
                    {
                        int ll, lc, rl, rc;
                        v.Left.GetCaretLineCol(out ll, out lc);
                        v.Right.GetCaretLineCol(out rl, out rc);
                        ShowShotDialog(new CompareSettingsDialog(v.LeftStartLine + 1, v.RightStartLine + 1, v.Left.LineCount, v.Right.LineCount,
                            ll + 1, rl + 1, _cfg.DiffFuzziness));
                    }
                }
                else if (_shotAction == "fuzzy0" || _shotAction == "fuzzy100" || _shotAction == "fuzzy30")
                {
                    _cfg.DiffFuzziness = _shotAction == "fuzzy0" ? 0 : (_shotAction == "fuzzy100" ? 100 : 30);
                    SyncFuzzBars();
                    foreach (var en in _entries) if (en.View.IsCompare) en.View.ScheduleDiff(true);
                    SetTransientMessage("对比模糊度：" + FuzzinessSummary(_cfg.DiffFuzziness) + "，正在重新对比…");
                }
                else if (_shotAction == "startline")
                {
                    var v = ActiveView;
                    if (v != null && v.IsCompare)
                    {
                        int ll, lc, rl, rc;
                        v.Left.GetCaretLineCol(out ll, out lc);
                        v.Right.GetCaretLineCol(out rl, out rc);
                        int ls = Math.Min(3, Math.Max(0, v.Left.LineCount - 1));
                        int rs = Math.Min(3, Math.Max(0, v.Right.LineCount - 1));
                        v.SetCompareStart(ls, rs);
                        SetTransientMessage("已设置对比起点：左第 " + (ls + 1) + " 行 / 右第 " + (rs + 1) + " 行，正在重新对比…");
                    }
                }
                else if (_shotAction == "edit")
                {
                    // 模拟用户输入：在活动窗格末尾追加一行，验证“修改标记 + 自动重新对比”
                    var p = ActivePane;
                    if (p != null)
                    {
                        p.FocusEditor();
                        p.Editor.Select(p.Editor.TextLength, 0);
                        p.Editor.SelectedText = "\r\n新增一行：测试编辑后自动重新对比。";
                    }
                }
                else if (_shotAction == "search")
                {
                    // 选中一个词后打开查找栏，验证搜索命中高亮
                    var p = ActivePane;
                    if (p != null)
                    {
                        int idx = p.Editor.Text.IndexOf("修罗", StringComparison.Ordinal);
                        if (idx >= 0) p.SelectRange(idx, 2);
                        ShowFind(false);
                    }
                }
                else if (_shotAction == "replaceall")
                {
                    // 打开替换栏并“全部替换”，验证批量替换与重新对比
                    var p = ActivePane;
                    if (p != null)
                    {
                        int idx = p.Editor.Text.IndexOf("恐惧", StringComparison.Ordinal);
                        if (idx >= 0) p.SelectRange(idx, 2);
                        ShowFind(true);
                        _findPanel.ReplaceTextBox.Text = "畏惧";
                        ReplaceAll();
                    }
                }
            }
            catch (Exception ex)
            {
                try { File.WriteAllText(_shotPath + ".action.err.txt", ex.ToString()); } catch { }
            }
        }

        /// <summary>自测用：发送真实的滚轮/键盘消息，确认用户操作路径也能触发同步滚动。</summary>
        private void RunWheelTest(DocumentView v)
        {
            var sb = new StringBuilder();
            int fails = 0;
            var left = v.Left; var right = v.Right;
            Action<int> pump = ms =>
            {
                var until = DateTime.UtcNow.AddMilliseconds(ms);
                while (DateTime.UtcNow < until) { Application.DoEvents(); System.Threading.Thread.Sleep(5); }
            };
            Action<string, bool, string> rec = (name, ok, info) =>
            {
                if (!ok) fails++;
                sb.AppendLine((ok ? "ok   " : "FAIL ") + name + " " + info);
            };
            Action<string, EditorPane, int, IntPtr> step = (name, src, msg, wparam) =>
            {
                int before = src.FirstVisibleLineNumber;
                Native.SendMessage(src.Editor.Handle, msg, wparam, IntPtr.Zero);
                pump(130);
                string detail;
                bool ok = CheckScrollAligned(v, src, out detail);
                rec(name, ok, "moved=" + (src.FirstVisibleLineNumber - before) + " " + detail);
            };
            Action<string, EditorPane, int> wheel = (name, src, delta) =>
            {
                Point pt = src.Editor.PointToScreen(new Point(src.Editor.ClientSize.Width / 2, src.Editor.ClientSize.Height / 2));
                Native.SetCursorPos(pt.X, pt.Y);
                pump(60);
                int before = src.FirstVisibleLineNumber;
                Native.mouse_event(0x0800, 0, 0, delta, UIntPtr.Zero);
                pump(160);
                string detail;
                bool ok = CheckScrollAligned(v, src, out detail);
                rec(name, ok, "moved=" + (src.FirstVisibleLineNumber - before) + " " + detail);
            };
            _shotKeepZOrder = true;
            TopMost = true;
            Activate();
            left.FocusEditor();
            pump(100);
            sb.AppendLine("focused=" + left.Editor.Focused + " active=" + (Form.ActiveForm == this));
            if (!_cfg.SyncScroll) _miSyncScroll.PerformClick();
            wheel("Wheel-L-Down", left, -120);
            wheel("Wheel-L-Down2", left, -240);
            wheel("Wheel-L-Up", left, 120);
            step("Key-L-PgDn", left, 0x0100, (IntPtr)0x22);
            step("Key-L-Down", left, 0x0100, (IntPtr)0x28);
            step("VScroll-L-Down", left, Native.WM_VSCROLL, (IntPtr)1);
            step("VScroll-L-PgDn", left, Native.WM_VSCROLL, (IntPtr)3);
            step("Thumb-L-Down", left, Native.WM_VSCROLL, (IntPtr)((12 << 16) | 5));
            right.FocusEditor();
            pump(180);
            {
                string detail;
                bool ok = CheckScrollAligned(v, right, out detail);
                rec("Focus-R", ok, detail + " topL=" + left.FirstVisibleLineNumber + " topR=" + right.FirstVisibleLineNumber);
            }
            wheel("Wheel-R-Down", right, -120);
            wheel("Wheel-R-Up", right, 120);
            step("Key-R-PgUp", right, 0x0100, (IntPtr)0x21);
            step("Thumb-R-Up", right, Native.WM_VSCROLL, (IntPtr)((4 << 16) | 5));
            _miSyncScroll.PerformClick();
            pump(80);
            {
                int l0 = left.FirstVisibleLineNumber, r0 = right.FirstVisibleLineNumber;
                Native.SendMessage(left.Editor.Handle, Native.WM_VSCROLL, (IntPtr)1, IntPtr.Zero);
                pump(150);
                bool ok = !_cfg.SyncScroll && right.FirstVisibleLineNumber == r0 && left.FirstVisibleLineNumber != l0;
                rec("SyncOff-L-independent", ok, "L " + l0 + "->" + left.FirstVisibleLineNumber + " R " + r0 + "->" + right.FirstVisibleLineNumber);
                int r1 = right.FirstVisibleLineNumber;
                Native.SendMessage(right.Editor.Handle, Native.WM_VSCROLL, (IntPtr)1, IntPtr.Zero);
                pump(150);
                ok = right.FirstVisibleLineNumber == r1 + 1;
                rec("SyncOff-R-independent", ok, "R " + r1 + "->" + right.FirstVisibleLineNumber);
            }
            _miSyncScroll.PerformClick();
            pump(180);
            {
                string detail;
                bool ok = CheckScrollAligned(v, right, out detail) || CheckScrollAligned(v, left, out detail);
                rec("SyncOn-realign", ok && _cfg.SyncScroll, detail);
            }
            sb.Insert(0, "wheeltest fails=" + fails + "\r\n");
            try { if (!string.IsNullOrEmpty(_shotPath)) File.WriteAllText(_shotPath + ".wheeltest.txt", sb.ToString(), Encoding.UTF8); } catch { }
            Diag.Log("wheeltest fails=" + fails);
        }

        /// <summary>仅用于截图自测：以非模态方式展示对话框，供定时截图捕获。</summary>
        private void ShowShotDialog(Form dlg)
        {
            if (_shotDialog != null) { try { _shotDialog.Dispose(); } catch { } }
            _shotDialog = dlg;
            dlg.FormClosed += (s, e) => { if (_shotDialog == dlg) _shotDialog = null; };
            // 非模态显示时 CenterParent 不一定生效，这里手动居中到主窗口内部，保证截图完整
            dlg.StartPosition = FormStartPosition.Manual;
            dlg.Location = new Point(
                Math.Max(0, Left + (Width - dlg.Width) / 2),
                Math.Max(0, Top + (Height - dlg.Height) / 2));
            dlg.Show(this);
        }

        /// <summary>自测用：在左右窗格触发用户式上下滚动，验证另一侧始终对齐到对应行（结果写入 &lt;shot&gt;.scrolltest.txt）。</summary>
        private void RunScrollAlignmentTest(DocumentView v)
        {
            var sb = new StringBuilder();
            int steps = 0, fails = 0;
            var left = v.Left;
            var right = v.Right;
            void RunPhase(string name, EditorPane src, int wParam, int times)
            {
                for (int i = 0; i < times; i++)
                {
                    int before = src.FirstVisiblePhysicalRow;
                    Native.SendMessage(src.Editor.Handle, Native.WM_VSCROLL, (IntPtr)wParam, IntPtr.Zero);
                    Application.DoEvents();
                    steps++;
                    int after = src.FirstVisiblePhysicalRow;
                    string detail;
                    bool ok = CheckScrollAligned(v, src, out detail);
                    if (!ok) fails++;
                    sb.AppendLine((ok ? "ok   " : "FAIL ") + name + " #" + (i + 1) + " moved=" + (after - before) + " " + detail);
                }
            }
            RunPhase("L-Down", left, 1, 8);
            RunPhase("R-Down", right, 1, 8);
            RunPhase("L-Up", left, 0, 6);
            RunPhase("R-Up", right, 0, 6);
            RunPhase("L-PgDn", left, 3, 3);
            RunPhase("R-PgDn", right, 3, 3);
            RunPhase("L-PgUp", left, 2, 3);
            string text = "scrolltest steps=" + steps + " fails=" + fails + "\r\n" + sb;
            try { if (!string.IsNullOrEmpty(_shotPath)) File.WriteAllText(_shotPath + ".scrolltest.txt", text, Encoding.UTF8); } catch { }
            Diag.Log("scrolltest steps=" + steps + " fails=" + fails);
        }

        private bool CheckScrollAligned(DocumentView v, EditorPane src, out string detail)
        {
            var other = src == v.Left ? v.Right : v.Left;
            var d = v.Diff;
            int st = src.FirstVisibleLineNumber, ot = other.FirstVisibleLineNumber;
            if (d == null) { detail = "no diff st=" + st + " ot=" + ot; return false; }
            bool fromLeft = src == v.Left;
            int srcStart = fromLeft ? v.LeftStartLine : v.RightStartLine;
            int dstStart = fromLeft ? v.RightStartLine : v.LeftStartLine;
            int expect = st < srcStart
                ? Math.Max(0, dstStart + (st - srcStart))
                : (fromLeft ? d.MapLeftToRight(st, true) : d.MapRightToLeft(st, true));
            int ws = src.FirstVisiblePhysicalRow, wo = other.FirstVisiblePhysicalRow;
            bool ok = ot == expect;
            if (!ok)
            {
                // 另一侧已滚到底：目标行无法再往上滚，允许夹在文末
                int totalPhys = Native.GetLineCount(other.Editor.Handle);
                int visRows = Math.Max(1, other.Editor.ClientSize.Height / Math.Max(1, other.Editor.Font.Height));
                if (wo + visRows >= totalPhys) ok = true;
            }
            detail = "srcTop=" + st + "(phys " + ws + ") otherTop=" + ot + "(phys " + wo + ") expect=" + expect;
            return ok;
        }

        private void TakeShot()
        {
            bool wasTop = TopMost;
            try
            {
                // 截图自测时确保窗口位于最前（不受前台窗口抢占影响）；弹出菜单时不改变层次
                if (!_shotKeepZOrder) TopMost = true;
                BringToFront();
                Activate();
                Application.DoEvents();
                using (var bmp = new Bitmap(Width, Height))
                {
                    using (var g = Graphics.FromImage(bmp)) g.CopyFromScreen(Location, Point.Empty, Size);
                    bmp.Save(_shotPath, System.Drawing.Imaging.ImageFormat.Png);
                }
            }
            catch (Exception ex)
            {
                try { File.WriteAllText(_shotPath + ".err.txt", ex.ToString()); } catch { }
            }
            finally
            {
                try { TopMost = wasTop; } catch { }
            }
        }

        private LoadedFile LoadWithFeedback(string path)
        {
            Cursor old = Cursor;
            try
            {
                Cursor = Cursors.WaitCursor;
                return TextFileIO.Load(path);
            }
            catch (Exception ex)
            {
                Cursor = old;
                MessageBox.Show(this, "无法打开文件：\n" + path + "\n\n" + ex.Message, "打开失败", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return null;
            }
            finally { Cursor = old; }
        }

        // ==================================================================
        // 异步打开（参考 EmEditor 的“后台加载、尽快可见”思路）
        // 读盘、编码识别与解码、换行归一化、行索引构建全部在线程池线程中完成（两份文件并行解码），
        // 界面线程只做最后一步：把已解码的文本交给编辑控件，并在需要时启动首次对比。
        // 启动参数指定的文件在窗口创建期间就开始预加载，与界面初始化重叠。
        // ==================================================================
        private void BeginOpen()
        {
            _openBusy++;
            if (_openBusy == 1) UseWaitCursor = true;
        }

        private void EndOpen()
        {
            if (_openBusy > 0) _openBusy--;
            if (_openBusy == 0) UseWaitCursor = false;
        }

        private static string NormPathKey(string path)
        {
            try { return Path.GetFullPath(path).ToUpperInvariant(); }
            catch { return (path ?? "").ToUpperInvariant(); }
        }

        private static Task<LoadedFile> StartLoad(string path)
        {
            var t = Task.Run(() => TextFileIO.Load(path));
            // 未被等待的加载任务失败时也把异常标记为已观察，避免 UnobservedTaskException
            t.ContinueWith(x => { var ignored = x.Exception; }, TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously);
            return t;
        }

        private void PreloadStartupFiles()
        {
            var files = ExtractStartupFiles();
            int n = Math.Min(2, files.Count);
            for (int i = 0; i < n; i++)
            {
                string p = files[i];
                string key = NormPathKey(p);
                lock (_preloads)
                {
                    if (_preloads.ContainsKey(key)) continue;
                    _preloads[key] = StartLoad(p);
                }
            }
        }

        private Task<LoadedFile> BeginLoad(string path)
        {
            string key = NormPathKey(path);
            lock (_preloads)
            {
                Task<LoadedFile> t;
                if (_preloads.TryGetValue(key, out t))
                {
                    _preloads.Remove(key);
                    return t;
                }
            }
            return StartLoad(path);
        }

        private async Task<LoadedFile> LoadFileAsync(string path)
        {
            try
            {
                return await BeginLoad(path).ConfigureAwait(true);
            }
            catch (Exception ex)
            {
                ShowOpenError(path, ex);
                return null;
            }
        }

        private void ShowOpenError(string path, Exception ex)
        {
            if (_disposed || IsDisposed) return;
            MessageBox.Show(this, "无法打开文件：\n" + path + "\n\n" + (ex == null ? "未知错误" : ex.Message), "打开失败", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        private void RememberFile(string path)
        {
            try
            {
                _cfg.AddRecent(path);
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir)) _cfg.LastOpenDir = dir;
                _cfg.Save();
            }
            catch { }
            _welcome.SetRecent(_cfg.RecentFiles);
        }

        private bool BringExistingOpen(string path)
        {
            string full;
            try { full = Path.GetFullPath(path); } catch { full = path; }
            for (int i = 0; i < _entries.Count; i++)
            {
                var v = _entries[i].View;
                var lp = v.Left.Doc.FilePath;
                if (!string.IsNullOrEmpty(lp) && string.Equals(lp, full, StringComparison.OrdinalIgnoreCase))
                {
                    ActivateTab(i);
                    v.SetActivePane(v.Left);
                    v.Left.FocusEditor();
                    SetTransientMessage("该文件已在标签页中打开");
                    return true;
                }
                if (v.Right != null && !string.IsNullOrEmpty(v.Right.Doc.FilePath) && string.Equals(v.Right.Doc.FilePath, full, StringComparison.OrdinalIgnoreCase))
                {
                    ActivateTab(i);
                    v.SetActivePane(v.Right);
                    v.Right.FocusEditor();
                    SetTransientMessage("该文件已在标签页中打开");
                    return true;
                }
            }
            return false;
        }

        private void OpenFilesDialog()
        {
            using (var dlg = new OpenFileDialog
            {
                Title = "打开 TXT 文件（按住 Ctrl 或 Shift 可同时选择两份进行对比）",
                Filter = "文本文件 (*.txt)|*.txt|所有文件 (*.*)|*.*",
                Multiselect = true,
                CheckFileExists = true,
                InitialDirectory = Directory.Exists(_cfg.LastOpenDir) ? _cfg.LastOpenDir : ""
            })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                string[] files = dlg.FileNames;
                if (files.Length == 0) return;
                if (files.Length >= 2)
                {
                    OpenCompareFiles(files[0], files[1]);
                    if (files.Length > 2) SetTransientMessage("一次最多同时对比两份文件，已打开前两份", 4500);
                }
                else
                {
                    OpenSingleFileAsNewTab(files[0]);
                }
            }
        }

        private void OpenComparePickTwoDialog()
        {
            using (var dlg = new OpenFileDialog
            {
                Title = "请同时选择两份 TXT 文件进行对比（按住 Ctrl 或 Shift 多选）",
                Filter = "文本文件 (*.txt)|*.txt|所有文件 (*.*)|*.*",
                Multiselect = true,
                CheckFileExists = true,
                InitialDirectory = Directory.Exists(_cfg.LastOpenDir) ? _cfg.LastOpenDir : ""
            })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                string[] files = dlg.FileNames;
                if (files.Length >= 2) OpenCompareFiles(files[0], files[1]);
                else if (files.Length == 1)
                {
                    OpenSingleFileAsNewTab(files[0]);
                    SetTransientMessage("已打开 1 份文件；按住 Ctrl 多选两份，或使用“打开对比文件”即可开始对比", 5000);
                }
            }
        }

        private void OpenCompareAction()
        {
            var v = ActiveView;
            if (v == null) { OpenComparePickTwoDialog(); return; }
            if (!v.IsCompare) { OpenSecondFileDialog(); return; }
            MessageBox.Show(this, "当前标签页已经在对比两份文件。\n\n如需开始新的对比，请先按 Ctrl+N 新建标签页，再使用“打开对比文件”，或直接多选两份 TXT 打开。",
                AppConfig.AppName, MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void OpenSecondFileDialog()
        {
            var v = ActiveView;
            if (v == null) { OpenComparePickTwoDialog(); return; }
            var basePane = v.ActivePane;
            if (v.IsCompare)
            {
                MessageBox.Show(this, "当前标签页已经在对比两份文件。\n\n请先关闭其中一个窗格，或新建标签页后再打开对比文件。",
                    AppConfig.AppName, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            string initialDir = "";
            try
            {
                if (!string.IsNullOrEmpty(basePane.Doc.FilePath)) initialDir = Path.GetDirectoryName(basePane.Doc.FilePath);
            }
            catch { }
            if (string.IsNullOrEmpty(initialDir) || !Directory.Exists(initialDir)) initialDir = Directory.Exists(_cfg.LastOpenDir) ? _cfg.LastOpenDir : "";
            using (var dlg = new OpenFileDialog
            {
                Title = "选择要与“" + basePane.Doc.DisplayName + "”对比的 TXT 文件",
                Filter = "文本文件 (*.txt)|*.txt|所有文件 (*.*)|*.*",
                Multiselect = false,
                CheckFileExists = true,
                InitialDirectory = initialDir
            })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                AttachCompareFile(v, basePane, dlg.FileName);
            }
        }

        private async Task AttachCompareFile(DocumentView view, EditorPane basePane, string path)
        {
            if (_openBusy > 0 || _disposed || IsDisposed) return;
            if (view == null || !view.IsCompare && view.Left != null)
            {
                string basePath = basePane != null && basePane.Doc != null ? basePane.Doc.FilePath : null;
                string fullNew, fullBase;
                try { fullNew = Path.GetFullPath(path); } catch { fullNew = path; }
                try { fullBase = string.IsNullOrEmpty(basePath) ? null : Path.GetFullPath(basePath); } catch { fullBase = basePath; }
                if (fullBase != null && string.Equals(fullBase, fullNew, StringComparison.OrdinalIgnoreCase))
                {
                    MessageBox.Show(this, "不能把同一个文件与自身进行对比，请选择另一份文件。", AppConfig.AppName, MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
            }
            BeginOpen();
            try
            {
                var lf = await LoadFileAsync(path);
                if (lf == null || _disposed || IsDisposed || view.IsDisposed || IndexOfView(view) < 0) return;
                var doc = TextDocument.FromFile(path, lf.Encoding, lf.Newline, false);
                view.AttachRight(doc, lf.Text, lf.Index);
                RememberFile(path);
                SetTransientMessage("已加载对比文件：" + doc.DisplayName + "，正在自动对比…");
            }
            finally { EndOpen(); }
        }

        private async Task OpenSingleFileAsNewTab(string path)
        {
            if (BringExistingOpen(path)) return;
            if (_openBusy > 0 || _disposed || IsDisposed) return;
            BeginOpen();
            try
            {
                Diag.Log("open single begin");
                var lf = await LoadFileAsync(path);
                Diag.Log("open single loaded");
                if (lf == null || _disposed || IsDisposed) return;
                var doc = TextDocument.FromFile(path, lf.Encoding, lf.Newline, false);
                var view = new DocumentView(this, doc, lf.Text, false, null, null, false, lf.Index);
                Diag.Log("open single view made");
                if (CanReuseActivePristine()) ReplaceActiveView(view);
                else AddTab(view, true);
                Diag.Log("open single added");
                RememberFile(path);
                SetTransientMessage("已打开：" + path);
                Diag.Log("open single done");
            }
            finally { EndOpen(); }
        }

        private async Task OpenCompareFiles(string pathA, string pathB)
        {
            if (_openBusy > 0 || _disposed || IsDisposed) return;
            string fullA, fullB;
            try { fullA = Path.GetFullPath(pathA); } catch { fullA = pathA; }
            try { fullB = Path.GetFullPath(pathB); } catch { fullB = pathB; }
            if (string.Equals(fullA, fullB, StringComparison.OrdinalIgnoreCase))
            {
                MessageBox.Show(this, "选择的两个文件相同，无法进行对比。", AppConfig.AppName, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            BeginOpen();
            try
            {
                Diag.Log("open compare begin");
                // 两份文件同时在线程池解码（各自独立），不互相等待
                Task<LoadedFile> ta = BeginLoad(pathA);
                Task<LoadedFile> tb = BeginLoad(pathB);
                LoadedFile lfA = null, lfB = null;
                Exception exA = null, exB = null;
                try { lfA = await ta.ConfigureAwait(true); } catch (Exception ex) { exA = ex; }
                if (lfA == null)
                {
                    ShowOpenError(pathA, exA);
                    return;
                }
                try { lfB = await tb.ConfigureAwait(true); } catch (Exception ex) { exB = ex; }
                if (_disposed || IsDisposed) return;
                Diag.Log("open compare loaded");
                if (lfB == null)
                {
                    // 第二份加载失败时保留第一份，避免用户操作完全落空
                    ShowOpenError(pathB, exB);
                    var d0 = TextDocument.FromFile(pathA, lfA.Encoding, lfA.Newline, false);
                    var v0 = new DocumentView(this, d0, lfA.Text, false, null, null, false, lfA.Index);
                    if (CanReuseActivePristine()) ReplaceActiveView(v0); else AddTab(v0, true);
                    RememberFile(pathA);
                    return;
                }
                var docA = TextDocument.FromFile(pathA, lfA.Encoding, lfA.Newline, false);
                var docB = TextDocument.FromFile(pathB, lfB.Encoding, lfB.Newline, false);
                var view = new DocumentView(this, docA, lfA.Text, false, docB, lfB.Text, false, lfA.Index, lfB.Index);
                Diag.Log("open compare view made");
                if (CanReuseActivePristine()) ReplaceActiveView(view);
                else AddTab(view, true);
                Diag.Log("open compare added");
                RememberFile(pathA);
                RememberFile(pathB);
                SetTransientMessage("正在对比：" + docA.DisplayName + "  ↔  " + docB.DisplayName);
                Diag.Log("open compare done");
            }
            finally { EndOpen(); }
        }

        private void OpenRecent(string path)
        {
            if (string.IsNullOrEmpty(path)) return;
            if (!File.Exists(path))
            {
                MessageBox.Show(this, "文件不存在或已被移动：\n" + path, AppConfig.AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _cfg.RecentFiles.RemoveAll(p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase));
                _cfg.Save();
                _welcome.SetRecent(_cfg.RecentFiles);
                return;
            }
            OpenSingleFileAsNewTab(path);
        }

        // ==================================================================
        // 拖放
        // ==================================================================
        private static void OnDragOverControl(DragEventArgs e)
        {
            if (e.Data != null && e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy;
            else e.Effect = DragDropEffects.None;
        }

        /// <summary>为控件挂接文件拖放：根据落点解析所属的 DocumentView 和 EditorPane。</summary>
        private void WireControlDrop(Control c, DocumentView fixedView)
        {
            if (c == null) return;
            c.AllowDrop = true;
            c.DragEnter += (s, e) => OnDragOverControl(e);
            c.DragOver += (s, e) => OnDragOverControl(e);
            c.DragDrop += (s, e) =>
            {
                var files = e.Data.GetData(DataFormats.FileDrop) as string[];
                if (files == null || files.Length == 0) return;
                var ctl = s as Control;
                DocumentView v = fixedView;
                EditorPane pane = null;
                if (ctl != null)
                {
                    Control cur = ctl;
                    while (cur != null)
                    {
                        if (pane == null) pane = cur as EditorPane;
                        if (v == null) v = cur as DocumentView;
                        cur = cur.Parent;
                    }
                }
                if (pane != null && pane.OwnerView != null) v = pane.OwnerView;
                if (v != null && pane == null) pane = v.ActivePane;
                HandleFileDrop(files, v, pane);
            };
        }

        private void SetupViewDropTargets(DocumentView view)
        {
            if (view == null) return;
            WireControlDrop(view, view);
            foreach (var pane in new[] { view.Left, view.Right })
            {
                if (pane == null) continue;
                WireControlDrop(pane, view);
                WireControlDrop(pane.Editor, view);
                WireControlDrop(pane.Header, view);
            }
        }

        private void HandleFileDrop(string[] files, DocumentView targetView, EditorPane targetPane)
        {
            if (files == null || files.Length == 0) return;
            if (files.Length >= 2)
            {
                OpenCompareFiles(files[0], files[1]);
                if (files.Length > 2) SetTransientMessage("一次最多同时对比两份文件，已打开前两份", 4500);
                return;
            }
            string path = files[0];
            if (targetView != null && !targetView.IsCompare && targetPane != null && IndexOfView(targetView) >= 0)
            {
                // 拖到单窗格上：作为对比文件加入当前标签
                string curPath = targetPane.Doc.FilePath;
                if (!string.IsNullOrEmpty(curPath))
                {
                    string f1, f2;
                    try { f1 = Path.GetFullPath(curPath); } catch { f1 = curPath; }
                    try { f2 = Path.GetFullPath(path); } catch { f2 = path; }
                    if (string.Equals(f1, f2, StringComparison.OrdinalIgnoreCase))
                    {
                        MessageBox.Show(this, "不能把文件与自身进行对比。", AppConfig.AppName, MessageBoxButtons.OK, MessageBoxIcon.Information);
                        return;
                    }
                }
                AttachCompareFile(targetView, targetPane, path);
                return;
            }
            OpenSingleFileAsNewTab(path);
        }

        // ==================================================================
        // 保存 / 重新加载 / 打印
        // ==================================================================
        private bool SaveActivePane(bool saveAs)
        {
            var pane = ActivePane;
            if (pane == null) return false;
            return SavePane(pane, saveAs);
        }

        private bool SavePane(EditorPane pane, bool saveAs)
        {
            if (pane == null || pane.Doc == null) return false;
            var doc = pane.Doc;
            string path = doc.FilePath;
            if (saveAs || string.IsNullOrEmpty(path))
            {
                string initDir = Directory.Exists(_cfg.LastSaveDir) ? _cfg.LastSaveDir : "";
                if (string.IsNullOrEmpty(initDir) && !string.IsNullOrEmpty(doc.FilePath))
                {
                    try { initDir = Path.GetDirectoryName(doc.FilePath); } catch { }
                }
                using (var dlg = new SaveFileDialog
                {
                    Title = saveAs ? "另存为" : "保存文件",
                    Filter = "文本文件 (*.txt)|*.txt|所有文件 (*.*)|*.*",
                    DefaultExt = "txt",
                    AddExtension = true,
                    OverwritePrompt = true,
                    FileName = doc.DisplayName,
                    InitialDirectory = initDir
                })
                {
                    if (dlg.ShowDialog(this) != DialogResult.OK) return false;
                    path = dlg.FileName;
                }
            }
            string text = pane.Text;
            var enc = doc.Encoding ?? TextEncodingInfo.Utf8;
            if (!enc.CanEncode(text))
            {
                var r = MessageBox.Show(this,
                    "当前保存编码 " + enc.DisplayName + " 无法表示文档中的部分字符（例如表情符号）。\n\n是否改用 UTF-8 编码保存？",
                    "编码提示", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (r != DialogResult.Yes) return false;
                enc = TextEncodingInfo.Utf8;
            }
            Cursor old = Cursor;
            try
            {
                Cursor = Cursors.WaitCursor;
                TextFileIO.Save(path, text, enc, doc.Newline);
            }
            catch (Exception ex)
            {
                Cursor = old;
                MessageBox.Show(this, "保存失败：\n" + path + "\n\n" + ex.Message, "保存失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }
            finally { Cursor = old; }
            doc.FilePath = path;
            doc.UntitledName = null;
            doc.Encoding = enc;
            pane.MarkSaved();
            try
            {
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir)) _cfg.LastSaveDir = dir;
                _cfg.AddRecent(path);
                _cfg.Save();
            }
            catch { }
            _welcome.SetRecent(_cfg.RecentFiles);
            RefreshTabStrip();
            UpdateStatusAndUi();
            SetTransientMessage("已保存：" + path);
            return true;
        }

        private bool SaveAll()
        {
            bool any = false;
            foreach (var en in _entries.ToList())
            {
                foreach (var pane in new[] { en.View.Left, en.View.Right })
                {
                    if (pane == null || pane.Doc == null || !pane.Doc.IsModified) continue;
                    any = true;
                    if (!SavePane(pane, false)) return false;
                }
            }
            if (!any) SetTransientMessage("没有需要保存的修改");
            else SetTransientMessage("已保存全部修改");
            return true;
        }

        private void ReloadActivePane()
        {
            var pane = ActivePane;
            if (pane == null || string.IsNullOrEmpty(pane.Doc.FilePath)) return;
            string path = pane.Doc.FilePath;
            if (pane.Doc.IsModified)
            {
                var r = MessageBox.Show(this, "「" + pane.Doc.DisplayName + "」有未保存的修改。\n重新加载将丢弃这些修改，是否继续？",
                    AppConfig.AppName, MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                if (r != DialogResult.Yes) return;
            }
            var lf = LoadWithFeedback(path);
            if (lf == null) return;
            var doc = TextDocument.FromFile(path, lf.Encoding, lf.Newline, false);
            pane.LoadContent(doc, lf.Text, false);
            var view = pane.OwnerView;
            if (view != null)
            {
                if (view.IsCompare) view.ScheduleDiff(true);
                else view.SetSingleModeSilent();
            }
            if (_findPanel.Visible) RefreshSearch(false, false);
            RefreshTabStrip();
            UpdateStatusAndUi();
            SetTransientMessage("已重新加载：" + path);
        }

        private void PrintActive()
        {
            var pane = ActivePane;
            if (pane == null) return;
            TextPrinter.Print(this, pane);
        }

        // ==================================================================
        // 编辑命令（根据焦点在查找框或编辑器分别处理）
        // ==================================================================
        private TextBox FocusedInput()
        {
            if (!_findPanel.Visible) return null;
            if (_findPanel.FindTextBox.Focused) return _findPanel.FindTextBox;
            if (_findPanel.ReplaceTextBox.Focused) return _findPanel.ReplaceTextBox;
            return null;
        }

        private void DoUndo()
        {
            var tb = FocusedInput();
            if (tb != null) { if (tb.CanUndo) tb.Undo(); return; }
            var p = ActivePane; if (p != null && p.Editor.CanUndo) p.Editor.Undo();
        }

        private void DoRedo()
        {
            var tb = FocusedInput();
            if (tb != null) return;
            var p = ActivePane; if (p != null && p.Editor.CanRedo) p.Editor.Redo();
        }

        private void DoCut()
        {
            var tb = FocusedInput();
            if (tb != null) { if (tb.SelectionLength > 0) tb.Cut(); UpdateUiState(); return; }
            var p = ActivePane; if (p != null && p.Editor.SelectionLength > 0) p.Editor.Cut();
        }

        private void DoCopy()
        {
            var tb = FocusedInput();
            if (tb != null) { if (tb.SelectionLength > 0) tb.Copy(); UpdateUiState(); return; }
            var p = ActivePane; if (p != null && p.Editor.SelectionLength > 0) p.Editor.Copy();
            UpdateUiState();
        }

        private void DoPaste()
        {
            var tb = FocusedInput();
            if (tb != null) { if (ClipboardHasText()) tb.Paste(); UpdateUiState(); return; }
            var p = ActivePane; if (p != null && ClipboardHasText()) p.Editor.Paste();
        }

        private void DoDelete()
        {
            var tb = FocusedInput();
            if (tb != null) { if (tb.SelectionLength > 0) tb.SelectedText = ""; UpdateUiState(); return; }
            var p = ActivePane; if (p != null && p.Editor.SelectionLength > 0) p.Editor.SelectedText = "";
        }

        private void DoSelectAll()
        {
            var tb = FocusedInput();
            if (tb != null) { tb.SelectAll(); UpdateUiState(); return; }
            var p = ActivePane; if (p != null) p.Editor.SelectAll();
        }

        // ==================================================================
        // 查找 / 替换
        // ==================================================================
        private void ShowFind(bool replace)
        {
            var pane = ActivePane;
            if (pane == null) return;
            string initial = null;
            string sel = pane.Editor.SelectedText;
            if (!string.IsNullOrEmpty(sel) && sel.Length <= 100 && sel.IndexOf('\n') < 0) initial = sel;
            if (initial == null && _findPanel.Visible && !string.IsNullOrEmpty(_findPanel.Query)) initial = _findPanel.Query;
            if (initial == null && !string.IsNullOrEmpty(_lastFindQuery)) initial = _lastFindQuery;
            _findPanel.Open(replace, initial, _searchCase);
            _findPanel.FocusFind();
            _searchQuery = _findPanel.Query ?? "";
            RefreshSearch(false, true);
            UpdateUiState();
        }

        private void CloseFindPanel()
        {
            if (!_findPanel.Visible) return;
            _closingFind = true;
            try
            {
                ClearInactiveSearchMarks(null); // 清除所有高亮
                var view = ActiveView;
                if (view != null)
                {
                    view.Left.SetSearchMarks(null, -1);
                    if (view.Right != null) view.Right.SetSearchMarks(null, -1);
                }
                _searchMatches = null;
                _searchIndex = -1;
                _findPanel.SetResult("", false);
                _findPanel.Visible = false;
            }
            finally { _closingFind = false; }
            var pane = ActivePane;
            if (pane != null) pane.FocusEditor();
            UpdateStatusAndUi();
        }

        private void ClearInactiveSearchMarks(EditorPane keep)
        {
            foreach (var en in _entries)
            {
                var v = en.View;
                if (v.Left != null && v.Left != keep && v.Left.SearchHighlightActive) v.Left.SetSearchMarks(null, -1);
                if (v.Right != null && v.Right != keep && v.Right.SearchHighlightActive) v.Right.SetSearchMarks(null, -1);
            }
        }

        private static List<SearchMatch> FindAllMatches(string text, string query, bool caseSensitive)
        {
            var list = new List<SearchMatch>();
            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(query)) return list;
            var cmp = caseSensitive ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
            int pos = 0;
            const int MaxMatches = 100000;
            while (pos <= text.Length - query.Length && list.Count < MaxMatches)
            {
                int idx = text.IndexOf(query, pos, cmp);
                if (idx < 0) break;
                list.Add(new SearchMatch(idx, query.Length));
                pos = idx + Math.Max(1, query.Length);
            }
            return list;
        }

        private void RefreshSearch(bool keepCurrent, bool selectMatch)
        {
            var pane = ActivePane;
            string query = _searchQuery ?? "";
            bool active = _findPanel.Visible && pane != null && query.Length > 0;
            if (!active)
            {
                ClearInactiveSearchMarks(null);
                if (pane != null)
                {
                    pane.SetSearchMarks(null, -1);
                    if (pane.OwnerView != null && pane.OwnerView.Right != null) pane.OwnerView.Right.SetSearchMarks(null, -1);
                }
                _searchMatches = null;
                _searchIndex = -1;
                if (_findPanel.Visible) _findPanel.SetResult("", false);
                return;
            }
            ClearInactiveSearchMarks(pane);
            var matches = FindAllMatches(pane.Text, query, _searchCase);
            _searchMatches = matches;
            if (matches.Count == 0)
            {
                _searchIndex = -1;
                pane.SetSearchMarks(null, -1);
                _findPanel.SetResult("无匹配", true);
                return;
            }
            int anchor = pane.Editor.SelectionStart;
            int idx = -1;
            if (keepCurrent && _searchIndex >= 0 && _searchIndex < matches.Count)
            {
                var cm = matches[_searchIndex];
                if (cm.Start >= anchor) idx = _searchIndex;
            }
            if (idx < 0)
            {
                for (int i = 0; i < matches.Count; i++)
                {
                    if (matches[i].Start >= anchor) { idx = i; break; }
                }
                if (idx < 0) idx = 0;
            }
            _searchIndex = idx;
            pane.SetSearchMarks(matches, idx);
            _findPanel.SetResult(matches.Count >= 100000 ? (idx + 1) + " / 100000+" : (idx + 1) + " / " + matches.Count, false);
            if (selectMatch)
            {
                var m = matches[idx];
                pane.SelectRange(m.Start, m.Length);
                pane.ScrollCaretIntoView();
            }
        }

        private void FindNext(bool forward)
        {
            var pane = ActivePane;
            if (pane == null) return;
            if (!_findPanel.Visible)
            {
                ShowFind(false);
                return;
            }
            if (string.IsNullOrEmpty(_searchQuery)) return;
            if (_searchMatches == null) RefreshSearch(false, false);
            int count = _searchMatches == null ? 0 : _searchMatches.Count;
            if (count == 0)
            {
                _findPanel.SetResult("无匹配", true);
                return;
            }
            int idx;
            if (_searchIndex < 0) idx = forward ? 0 : count - 1;
            else idx = ((_searchIndex + (forward ? 1 : -1)) % count + count) % count;
            _searchIndex = idx;
            pane.SetSearchMarks(_searchMatches, idx);
            var m = _searchMatches[idx];
            pane.SelectRange(m.Start, m.Length);
            pane.ScrollCaretIntoView();
            _findPanel.SetResult((idx + 1) + " / " + count, false);
            UpdateUiState();
        }

        private void ReplaceCurrent()
        {
            var pane = ActivePane;
            if (pane == null) return;
            if (!_findPanel.Visible) { ShowFind(true); return; }
            string query = _searchQuery ?? "";
            if (query.Length == 0) return;
            if (_searchMatches == null) RefreshSearch(false, true);
            if (_searchMatches == null || _searchMatches.Count == 0 || _searchIndex < 0 || _searchIndex >= _searchMatches.Count)
            {
                _findPanel.SetResult("无匹配", true);
                return;
            }
            var m = _searchMatches[_searchIndex];
            if (!(pane.Editor.SelectionStart == m.Start && pane.Editor.SelectionLength == m.Length))
            {
                pane.SelectRange(m.Start, m.Length);
                pane.ScrollCaretIntoView();
                return;
            }
            string repl = _findPanel.Replacement ?? "";
            pane.ReplaceSelection(repl);
            RefreshSearch(false, true);
            SetTransientMessage("已替换 1 处");
        }

        private void ReplaceAll()
        {
            var pane = ActivePane;
            if (pane == null) return;
            string query = _searchQuery ?? "";
            if (query.Length == 0) return;
            string repl = _findPanel.Replacement ?? "";
            var matches = FindAllMatches(pane.Text, query, _findPanel.CaseSensitive);
            if (matches.Count == 0)
            {
                RefreshSearch(false, false);
                _findPanel.SetResult("无匹配", true);
                return;
            }
            pane.BeginBulkUpdate();
            try
            {
                for (int i = matches.Count - 1; i >= 0; i--)
                {
                    var m = matches[i];
                    pane.SelectRange(m.Start, m.Length);
                    pane.Editor.SelectedText = repl;
                }
                pane.Editor.Select(Math.Min(pane.Editor.TextLength, matches[0].Start + repl.Length), 0);
            }
            finally
            {
                pane.EndBulkUpdate();
            }
            _searchIndex = -1;
            RefreshSearch(false, true);
            SetTransientMessage("已全部替换 " + matches.Count + " 处");
            UpdateStatusAndUi();
        }

        // ==================================================================
        // 转到行 / 字体 / 缩放 / 视图开关 / 主题
        // ==================================================================
        private void GoToLine()
        {
            var pane = ActivePane;
            if (pane == null) return;
            int line, col;
            pane.GetCaretLineCol(out line, out col);
            int maxLine = pane.LineCount;
            string val = InputDialog.Show(this, "转到行", "行号（1 - " + maxLine + "）：", (line + 1).ToString(),
                "输入行号后按 Enter 跳转，Esc 取消", s =>
                {
                    int n;
                    if (!int.TryParse((s ?? "").Trim(), out n) || n < 1 || n > maxLine)
                        return "请输入 1 到 " + maxLine + " 之间的整数。";
                    return null;
                });
            if (val == null) return;
            int target;
            if (!int.TryParse(val.Trim(), out target)) return;
            pane.ScrollToLine(target - 1, false, true);
            pane.FocusEditor();
            SetTransientMessage("已转到第 " + target + " 行");
        }

        private void ChooseFont()
        {
            var pane = ActivePane;
            using (var fd = new FontDialog
            {
                ShowEffects = false, ShowColor = false, FontMustExist = true, AllowVerticalFonts = false,
                Font = pane != null ? pane.Editor.Font : new Font(UiFonts.UiFamily, _cfg.FontSize)
            })
            {
                if (fd.ShowDialog(this) != DialogResult.OK) return;
                string fam = fd.Font.FontFamily.Name;
                float sz = Math.Max(6f, Math.Min(48f, fd.Font.SizeInPoints));
                _cfg.FontName = fam;
                _cfg.FontSize = (float)Math.Round(sz, 1);
                foreach (var en in _entries) en.View.ApplyFont();
                _cfg.Save();
                UpdateStatusAndUi();
                SetTransientMessage("字体已设置为 " + fam + "，" + _cfg.FontSize.ToString("0.#") + " pt");
            }
        }

        public void ZoomBy(int delta)
        {
            float cur = _cfg.FontSize;
            float next = Math.Max(6f, Math.Min(48f, (float)Math.Round(cur) + delta));
            if (Math.Abs(next - cur) < 0.01f) return;
            _cfg.FontSize = next;
            foreach (var en in _entries) en.View.ApplyFont();
            _cfg.Save();
            UpdateStatusAndUi();
            SetTransientMessage("字号：" + next.ToString("0.#") + " pt");
        }

        private void ResetZoom()
        {
            if (Math.Abs(_cfg.FontSize - 11f) < 0.01f) return;
            _cfg.FontSize = 11f;
            foreach (var en in _entries) en.View.ApplyFont();
            _cfg.Save();
            UpdateStatusAndUi();
            SetTransientMessage("字号已重置为 11 pt");
        }

        private void ToggleWordWrap()
        {
            _cfg.WordWrap = !_cfg.WordWrap;
            _cfg.Save();
            foreach (var en in _entries) en.View.ApplyTextOptions();
            UpdateStatusAndUi();
            SetTransientMessage("自动换行：" + (_cfg.WordWrap ? "开" : "关"));
        }

        private void ToggleOverview()
        {
            _cfg.ShowOverview = !_cfg.ShowOverview;
            _cfg.Save();
            foreach (var en in _entries)
            {
                if (en.View.Left != null) en.View.Left.UpdateOverviewVisibility();
                if (en.View.Right != null) en.View.Right.UpdateOverviewVisibility();
            }
            UpdateStatusAndUi();
            SetTransientMessage("差异概览条：" + (_cfg.ShowOverview ? "显示" : "隐藏"));
        }

        private void ToggleSyncScroll()
        {
            var view = ActiveView;
            if (view == null || !view.IsCompare) return;
            _cfg.SyncScroll = !_cfg.SyncScroll;
            _cfg.Save();
            if (_cfg.SyncScroll) view.ResyncScrollNow();
            UpdateStatusAndUi();
            SetTransientMessage("同步滚动：" + (_cfg.SyncScroll ? "开（双窗对比时上下滚动左右联动）" : "关（两窗格各自独立滚动）"));
        }

        private void ToggleIgnoreWhitespace()
        {
            _cfg.IgnoreWhitespace = !_cfg.IgnoreWhitespace;
            _cfg.Save();
            foreach (var en in _entries) if (en.View.IsCompare) en.View.ScheduleDiff(true);
            UpdateStatusAndUi();
            SetTransientMessage(_cfg.IgnoreWhitespace ? "已忽略行首尾空白，重新对比中…" : "已恢复严格对比，重新对比中…");
        }

        // ==================================================================
        // 小说校对工具
        // ==================================================================
        private void RunNovelAddIndent()
        {
            ApplyNovelOp("添加行首缩进", true, t => NovelTools.AddIndent(t, _cfg.IndentText, _cfg.ChapterPattern, _cfg.IndentSkipChapter));
        }

        private void RunNovelRemoveIndent()
        {
            ApplyNovelOp("删除行首缩进", true, t => NovelTools.RemoveIndent(t, _cfg.ChapterPattern, _cfg.IndentSkipChapter));
        }

        private void RunNovelAddBlankLines()
        {
            ApplyNovelOp("段间添加空行", true, t => NovelTools.AddBlankLines(t));
        }

        private void RunNovelRemoveBlankLines()
        {
            ApplyNovelOp("删除空行", true, t => NovelTools.RemoveBlankLines(t));
        }

        private void RunNovelChapterToArabic()
        {
            ApplyNovelOp("章节数字：汉字 → 阿拉伯数字", true, t => NovelTools.ConvertChapterNumbers(t, _cfg.ChapterPattern, true, _cfg.ChapterNumDigitStyle));
        }

        private void RunNovelChapterToChinese()
        {
            ApplyNovelOp("章节数字：阿拉伯数字 → 汉字", true, t => NovelTools.ConvertChapterNumbers(t, _cfg.ChapterPattern, false, _cfg.ChapterNumDigitStyle));
        }

        private void RunNovelPunctToFull()
        {
            ApplyNovelOp("半角标点转全角", false, t => NovelTools.PunctuationToFullWidth(t));
        }

        private void RunNovelPunctToHalf()
        {
            ApplyNovelOp("全角符号转半角", false, t => NovelTools.FullWidthToHalfWidth(t));
        }

        private enum NovelOpOutcome { Applied, NoChange, Empty, Failed }

        /// <summary>
        /// 对活动窗格应用一次小说校对整理操作：有选区时只处理选区（行操作自动扩展到整行），
        /// 无选区时处理全文；全部通过 RichTextBox 的正常编辑通道完成，可用 Ctrl+Z 撤销并自动触发重新对比。
        /// 双窗对比时会先询问是否同时应用到左右两个窗口的文件。
        /// </summary>
        private void ApplyNovelOp(string title, bool lineBased, Func<string, NovelOpResult> op)
        {
            ApplyNovelOp(title, lineBased, op, false);
        }

        private void ApplyNovelOp(string title, bool lineBased, Func<string, NovelOpResult> op, bool skipPrompt)
        {
            var view = ActiveView;
            var pane = ActivePane;
            if (view == null || pane == null || pane.Doc == null) return;
            if (view.IsCompare && !skipPrompt)
            {
                if (!string.IsNullOrEmpty(_shotPath)) _shotPrompted = true;
                var r = MessageBox.Show(this,
                    "当前同时打开了左右两个窗口进行对比。\n\n是否把“" + title + "”同时应用到两个窗口内的文件？\n\n" +
                    "· 是：左右两个窗口都执行\n· 否：只处理当前活动窗口\n· 取消：不执行任何操作",
                    AppConfig.AppName, MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
                if (r == DialogResult.Cancel) return;
                if (r == DialogResult.Yes)
                {
                    ApplyNovelOpToBoth(view, title, lineBased, op);
                    return;
                }
            }
            int aff;
            string err;
            var outcome = ApplyNovelOpToPane(pane, title, lineBased, op, out aff, out err);
            if (outcome == NovelOpOutcome.Applied)
            {
                pane.FocusEditor();
                SetTransientMessage(title + "：共 " + aff + " 处修改（Ctrl+Z 可撤销）", 4500);
                UpdateStatusAndUi();
            }
            else if (outcome == NovelOpOutcome.Failed)
            {
                MessageBox.Show(this, title + "失败：" + err, AppConfig.AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            else if (outcome == NovelOpOutcome.Empty)
            {
                SetTransientMessage(title + "：没有需要处理的内容");
            }
            else
            {
                SetTransientMessage(title + "：没有需要修改的内容");
            }
        }

        /// <summary>把一个小说校对操作同时应用到左右两个窗格。</summary>
        private void ApplyNovelOpToBoth(DocumentView view, string title, bool lineBased, Func<string, NovelOpResult> op)
        {
            var panes = new List<EditorPane>();
            if (view.Left != null) panes.Add(view.Left);
            if (view.Right != null) panes.Add(view.Right);
            int total = 0, ok = 0;
            var parts = new List<string>();
            string err = null;
            Cursor old = Cursor;
            try
            {
                Cursor = Cursors.WaitCursor;
                foreach (var p in panes)
                {
                    int aff;
                    string e;
                    var outcome = ApplyNovelOpToPane(p, title, lineBased, op, out aff, out e);
                    string side = p == view.Left ? "左窗格" : "右窗格";
                    if (outcome == NovelOpOutcome.Applied) { ok++; total += aff; parts.Add(side + " " + aff + " 处"); }
                    else if (outcome == NovelOpOutcome.NoChange) parts.Add(side + "无需修改");
                    else if (outcome == NovelOpOutcome.Empty) parts.Add(side + "没有可处理的内容");
                    else { err = e; break; }
                }
            }
            finally { Cursor = old; }
            var active = view.ActivePane;
            if (active != null) active.FocusEditor();
            UpdateStatusAndUi();
            if (err != null)
            {
                MessageBox.Show(this, title + "失败：" + err, AppConfig.AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            string detail = string.Join("，", parts.ToArray());
            if (ok == 0)
            {
                SetTransientMessage(title + "：没有需要修改的内容（" + detail + "）", 4500);
                return;
            }
            SetTransientMessage(title + "：已同时应用到两个窗口，共 " + total + " 处修改（" + detail + "；Ctrl+Z 可撤销）", 5000);
        }

        private NovelOpOutcome ApplyNovelOpToPane(EditorPane pane, string title, bool lineBased, Func<string, NovelOpResult> op, out int affected, out string error)
        {
            affected = 0;
            error = null;
            if (pane == null || pane.Doc == null) return NovelOpOutcome.Empty;
            var rtb = pane.Editor;
            int textLen = rtb.TextLength;
            int selStart = Math.Max(0, Math.Min(textLen, rtb.SelectionStart));
            int selLen = Math.Max(0, Math.Min(textLen - selStart, rtb.SelectionLength));
            bool hasSel = selLen > 0;
            int spanStart, spanLen;
            if (hasSel)
            {
                if (lineBased)
                {
                    int ls, le;
                    pane.GetSelectionLineSpan(out ls, out le);
                    spanStart = ls;
                    spanLen = Math.Max(0, le - ls);
                }
                else
                {
                    spanStart = selStart;
                    spanLen = selLen;
                }
            }
            else
            {
                spanStart = 0;
                spanLen = textLen;
            }
            if (spanLen <= 0 && textLen > 0) return NovelOpOutcome.Empty;
            string src = textLen == 0 ? "" : rtb.Text.Substring(spanStart, Math.Min(spanLen, textLen - spanStart));
            NovelOpResult res;
            try
            {
                res = op(src);
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return NovelOpOutcome.Failed;
            }
            if (res.Affected <= 0 || res.Text == null || res.Text == src) return NovelOpOutcome.NoChange;
            int firstVis = pane.FirstVisibleLineNumber;
            Cursor old = Cursor;
            try
            {
                Cursor = Cursors.WaitCursor;
                rtb.Select(spanStart, spanLen);
                rtb.SelectedText = res.Text;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return NovelOpOutcome.Failed;
            }
            finally { Cursor = old; }
            if (hasSel)
            {
                pane.SelectRange(spanStart, res.Text.Length);
            }
            else
            {
                int newLen = rtb.TextLength;
                pane.SelectRange(Math.Max(0, Math.Min(newLen, selStart)), 0);
                pane.ScrollTopToLine(Math.Min(firstVis, Math.Max(0, pane.LineCount - 1)));
            }
            affected = res.Affected;
            return NovelOpOutcome.Applied;
        }

        private void ShowNovelToolsSettings()
        {
            using (var dlg = new NovelToolsDialog(_cfg.IndentText, _cfg.IndentSkipChapter, _cfg.ChapterPattern, _cfg.ChapterNumDigitStyle))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                _cfg.IndentText = dlg.IndentText;
                _cfg.IndentSkipChapter = dlg.SkipChapterLines;
                _cfg.ChapterPattern = dlg.ChapterPattern;
                _cfg.ChapterNumDigitStyle = dlg.DigitStyle;
                _cfg.Save();
            }
            SetTransientMessage("小说校对工具设置已保存");
        }

        private void ShowCompareSettings()
        {
            var view = ActiveView;
            if (view == null || !view.IsCompare) return;
            int lLine, lCol, rLine, rCol;
            view.Left.GetCaretLineCol(out lLine, out lCol);
            view.Right.GetCaretLineCol(out rLine, out rCol);
            using (var dlg = new CompareSettingsDialog(
                view.LeftStartLine + 1, view.RightStartLine + 1,
                view.Left.LineCount, view.Right.LineCount,
                lLine + 1, rLine + 1, _cfg.DiffFuzziness))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                bool fuzzChanged = _cfg.DiffFuzziness != dlg.Fuzziness;
                _cfg.DiffFuzziness = dlg.Fuzziness;
                if (fuzzChanged) _cfg.Save();
                view.SetCompareStart(dlg.LeftLine - 1, dlg.RightLine - 1);
                SyncFuzzBars();
                if (fuzzChanged)
                {
                    foreach (var en in _entries)
                    {
                        if (en.View.IsCompare) en.View.ScheduleDiff(true);
                    }
                }
                UpdateStatusAndUi();
                string msg = "对比设置已应用：起点 左第 " + dlg.LeftLine + " 行 / 右第 " + dlg.RightLine + " 行";
                if (dlg.Fuzziness != 50) msg += "，模糊度 " + dlg.Fuzziness;
                SetTransientMessage(msg + "，正在重新对比…", 4500);
            }
        }

        private Timer _fuzzSaveTimer;
        private bool _fuzzSavePending;

        private static string FuzzinessSummary(int value)
        {
            string d = CompareSettingsDialog.DescribeFuzziness(value);
            if (d.StartsWith("当前：", StringComparison.Ordinal)) d = d.Substring(3);
            return d;
        }

        /// <summary>底部模糊度快速栏被拖动/按键调节时调用：更新配置并让所有对比标签页重新对比（防抖保存）。</summary>
        public void ApplyFuzzinessQuick(int value)
        {
            value = Math.Max(0, Math.Min(100, value));
            _cfg.DiffFuzziness = value;
            foreach (var en in _entries)
            {
                var v = en.View;
                if (!v.IsCompare) continue;
                v.SetFuzzinessDisplay(value);
                v.ScheduleDiff(false);
            }
            if (_fuzzSaveTimer == null)
            {
                _fuzzSaveTimer = new Timer { Interval = 700 };
                _fuzzSaveTimer.Tick += (s, e) =>
                {
                    _fuzzSaveTimer.Stop();
                    if (!_fuzzSavePending) return;
                    _fuzzSavePending = false;
                    try { _cfg.Save(); } catch { }
                };
            }
            _fuzzSavePending = true;
            _fuzzSaveTimer.Stop();
            _fuzzSaveTimer.Start();
            SetTransientMessage("对比模糊度：" + FuzzinessSummary(value) + "，正在重新对比…", 2500);
        }

        /// <summary>把配置中的模糊度同步到所有标签页的底部模糊度栏。</summary>
        private void SyncFuzzBars()
        {
            foreach (var en in _entries)
            {
                if (en.View.IsCompare) en.View.SetFuzzinessDisplay(_cfg.DiffFuzziness);
            }
        }

        // ==================================================================
        // 对比操作
        // ==================================================================
        private void RecompareActive()
        {
            var v = ActiveView;
            if (v == null || !v.IsCompare) return;
            v.ScheduleDiff(true);
            SetTransientMessage("正在重新对比…");
        }

        private void NavigateDiff(int delta)
        {
            var v = ActiveView;
            if (v == null || !v.IsCompare) return;
            v.NavigateDiff(delta);
        }

        private void SwapActive()
        {
            var v = ActiveView;
            if (v == null || !v.IsCompare) return;
            v.SwapSides();
            SetTransientMessage("已交换左右文件，正在重新对比…");
        }

        private void SetActiveEncoding(TextEncodingInfo enc)
        {
            var pane = ActivePane;
            if (pane == null || pane.Doc == null) return;
            var doc = pane.Doc;
            if (doc.Encoding.Key == enc.Key) return;
            doc.Encoding = enc;
            if (!string.IsNullOrEmpty(doc.FilePath) || pane.Editor.TextLength > 0) doc.IsModified = true;
            pane.UpdateHeader();
            RefreshTabStrip();
            UpdateStatusAndUi();
            SetTransientMessage("保存编码已切换为 " + enc.DisplayName + "，保存后生效");
        }

        private void SetActiveNewline(string nl)
        {
            var pane = ActivePane;
            if (pane == null || pane.Doc == null) return;
            var doc = pane.Doc;
            if (doc.Newline == nl) return;
            doc.Newline = nl;
            if (!string.IsNullOrEmpty(doc.FilePath) || pane.Editor.TextLength > 0) doc.IsModified = true;
            pane.UpdateHeader();
            RefreshTabStrip();
            UpdateStatusAndUi();
            SetTransientMessage("保存换行符已切换为 " + TextFileIO.NewlineDisplay(nl) + "，保存后生效");
        }

        private void OpenConfigLocation(bool selectConfig)
        {
            try
            {
                if (selectConfig)
                {
                    if (!File.Exists(_cfg.ConfigPath)) _cfg.Save();
                    Process.Start("explorer.exe", "/select,\"" + _cfg.ConfigPath + "\"");
                }
                else
                {
                    Process.Start("explorer.exe", "\"" + AppPaths.ExeDir + "\"");
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "无法打开文件夹：" + ex.Message, AppConfig.AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void ShowHelp()
        {
            using (var dlg = new HelpDialog("使用说明与快捷键", "使用说明与快捷键", AppConfig.AppName + " · 让两份稿件的每一处改动都清晰可见", true))
                dlg.ShowDialog(this);
        }

        private void ShowAbout()
        {
            using (var dlg = new HelpDialog("关于 " + AppConfig.AppName, AppConfig.AppName, "版本 1.3.1 · 绿色单文件 · C# WinForms", false))
                dlg.ShowDialog(this);
        }

        // ==================================================================
        // 快捷键与消息钩子
        // ==================================================================
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.Oemplus) || keyData == (Keys.Control | Keys.Add) || keyData == (Keys.Control | Keys.Shift | Keys.Oemplus))
            {
                ZoomBy(1); return true;
            }
            if (keyData == (Keys.Control | Keys.OemMinus) || keyData == (Keys.Control | Keys.Subtract))
            {
                ZoomBy(-1); return true;
            }
            if (keyData == (Keys.Control | Keys.D0) || keyData == (Keys.Control | Keys.NumPad0))
            {
                ResetZoom(); return true;
            }
            if (keyData == Keys.F6)
            {
                var v = ActiveView;
                if (v != null && v.IsCompare) v.SwitchActivePane();
                return true;
            }
            if (keyData == Keys.Escape && _findPanel.Visible)
            {
                CloseFindPanel();
                return true;
            }
            if (keyData == (Keys.Control | Keys.Tab)) { SelectRelativeTab(1); return true; }
            if (keyData == (Keys.Control | Keys.Shift | Keys.Tab)) { SelectRelativeTab(-1); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void OnFormClosingHandler(object sender, FormClosingEventArgs e)
        {
            if (_forceClosing)
            {
                _disposed = true;
                SaveWindowState(); _cfg.Save();
                return;
            }
            if (e.CloseReason == CloseReason.WindowsShutDown || e.CloseReason == CloseReason.TaskManagerClosing)
            {
                // 系统关机时直接保存配置，不再弹出保存询问
                _disposed = true;
                SaveWindowState(); _cfg.Save();
                return;
            }
            foreach (var en in _entries.ToList())
            {
                var panes = new[] { en.View.Left, en.View.Right }.Where(p => p != null).ToArray();
                if (!ConfirmClosePanes(panes))
                {
                    e.Cancel = true;
                    return;
                }
            }
            _disposed = true;
            SaveWindowState();
            _cfg.Save();
        }
    }
}
