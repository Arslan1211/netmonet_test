using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using NetmonetInstaller.Models;
using NetmonetInstaller.Services;

namespace NetmonetInstaller
{
    public class MainForm : Form
    {
        private readonly SettingsManager _settings;
        private readonly ToolTip _toolTip = new ToolTip();
        private Logger _logger;
        private volatile bool _isBusy;
        private volatile bool _cancelRequested;

        // Header status
        private Label _lblHeaderInfo;
        private Label _lblRuntimeStatus;
        private Label _lblSettingsSource;

        // Main TabControl
        private TabControl _tabs;

        // Tab 1: iiko
        private TextBox _txtIikoMrcToken;
        private TextBox _txtIikoPin;
        private Button _btnUpdateIikoRSoftJson;

        private Label _lblIikoDetectedVersion;
        private ComboBox _cmbPreviewVersion;
        private TextBox _txtPluginVersion;
        private TextBox _txtDefaultWpid;
        private TextBox _txtDefaultCode;
        private ComboBox _cmbQrSize;
        private ComboBox _cmbQrCorrection;
        private Label _lblQrWarning;
        private CheckBox _chkUseGroupCode;
        private CheckBox _chkQrPayEnabled;
        private CheckBox _chkPrecheckEnabled;
        private CheckBox _chkFiscalEnabled;
        private Button _btnUpdateIikoPluginJson;

        private TextBox _txtPort;
        private CheckBox _chkReservePort;
        private Button _btnReservePortNow;
        private CheckBox _chkIikoCreateTask;
        private TextBox _txtIikoTaskTime;
        private Button _btnIikoCreateTaskNow;

        private Button _btnIikoRunInstall;
        private Button _btnIikoCancel;

        // Tab 2: R-Keeper 7
        private TextBox _txtRkMrcToken;
        private TextBox _txtXmlInterface;
        private TextBox _txtUserLogin;
        private TextBox _txtUserPassword;
        private Button _btnUpdateRkRSoftJson;

        private CheckBox _chkRkCreateTask;
        private TextBox _txtRkTaskTime;
        private Button _btnRkCreateTaskNow;

        private Button _btnRkRunInstall;
        private Button _btnRkCancel;

        // Tab 3: Win7 Components
        private Label _lblWin7ArchHint;
        private TextBox _txtWin7DownloadDir;
        private GroupBox _grpWin7x64;
        private GroupBox _grpWin7x32;
        private readonly List<Win7CheckboxBinding> _win7Checkboxes = new List<Win7CheckboxBinding>();
        private Button _btnWin7SelectCurrent;
        private Button _btnWin7SelectAll;
        private Button _btnWin7Clear;
        private Button _btnWin7DownloadOnly;
        private Button _btnWin7DownloadAndInstall;

        // Tab 4: settings.ini
        private TextBox _txtRemoteUrl;
        private TextBox _txtIniPreview;
        private Button _btnSyncRemoteIni;
        private Button _btnReloadLocalIni;
        private Button _btnOpenIniFile;
        private Button _btnOpenLogsDir;

        // Bottom Progress & Log
        private ProgressBar _progressBar;
        private Label _lblStatus;
        private TextBox _txtFullLog;

        private class Win7CheckboxBinding
        {
            public CheckBox CheckBox;
            public string Arch;
            public string Key;
            public string Url;
        }

        public MainForm()
        {
            _settings = new SettingsManager();
            InitializeUi();
            InitializeState();
        }

        private void InitializeUi()
        {
            SuspendLayout();

            Text = "Netmonet Installer";
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            ClientSize = new Size(356, 428);
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Segoe UI", 8.25F, FontStyle.Regular, GraphicsUnit.Point);

            int cw = ClientSize.Width; // 356

            // Top Info Bar (2 lines: OS + .NET 6 status)
            Panel headerPanel = new Panel();
            headerPanel.Size = new Size(cw, 36);
            headerPanel.Dock = DockStyle.Top;
            headerPanel.BackColor = Color.FromArgb(240, 244, 248);

            _lblHeaderInfo = new Label();
            _lblHeaderInfo.Location = new Point(6, 3);
            _lblHeaderInfo.Size = new Size(cw - 70, 15);
            _lblHeaderInfo.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _lblHeaderInfo.AutoEllipsis = true;
            _lblHeaderInfo.Font = new Font(Font, FontStyle.Bold);
            headerPanel.Controls.Add(_lblHeaderInfo);

            _lblRuntimeStatus = new Label();
            _lblRuntimeStatus.Location = new Point(6, 19);
            _lblRuntimeStatus.Size = new Size(cw - 12, 15);
            _lblRuntimeStatus.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _lblRuntimeStatus.AutoEllipsis = true;
            headerPanel.Controls.Add(_lblRuntimeStatus);

            _lblSettingsSource = new Label();
            _lblSettingsSource.Location = new Point(cw - 62, 3);
            _lblSettingsSource.Size = new Size(56, 15);
            _lblSettingsSource.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _lblSettingsSource.TextAlign = ContentAlignment.TopRight;
            _lblSettingsSource.ForeColor = Color.DimGray;
            headerPanel.Controls.Add(_lblSettingsSource);

            // Bottom Status & Progress Panel
            Panel bottomPanel = new Panel();
            bottomPanel.Size = new Size(cw, 34);
            bottomPanel.Dock = DockStyle.Bottom;

            _lblStatus = new Label();
            _lblStatus.Location = new Point(6, 3);
            _lblStatus.Size = new Size(cw - 12, 15);
            _lblStatus.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _lblStatus.AutoEllipsis = true;
            _lblStatus.Text = "Готов.";
            bottomPanel.Controls.Add(_lblStatus);

            _progressBar = new ProgressBar();
            _progressBar.Location = new Point(6, 20);
            _progressBar.Size = new Size(cw - 12, 9);
            _progressBar.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _progressBar.Minimum = 0;
            _progressBar.Maximum = 100;
            bottomPanel.Controls.Add(_progressBar);

            // Tabs — pre-size TabControl and TabPages BEFORE adding anchored children!
            int tabBodyHeight = 332;
            int tabPageWidth = cw - 8;

            _tabs = new TabControl();
            _tabs.Size = new Size(cw, tabBodyHeight + 24);
            _tabs.Dock = DockStyle.Fill;

            TabPage tabIiko = new TabPage("iiko");
            tabIiko.Size = new Size(tabPageWidth, tabBodyHeight);
            tabIiko.Padding = new Padding(2);
            tabIiko.AutoScroll = true;
            BuildIikoTab(tabIiko);

            TabPage tabRKeeper = new TabPage("R-Keeper 7");
            tabRKeeper.Size = new Size(tabPageWidth, tabBodyHeight);
            tabRKeeper.Padding = new Padding(2);
            tabRKeeper.AutoScroll = true;
            BuildRKeeperTab(tabRKeeper);

            TabPage tabWin7 = new TabPage("Win7");
            tabWin7.Size = new Size(tabPageWidth, tabBodyHeight);
            tabWin7.Padding = new Padding(2);
            tabWin7.AutoScroll = true;
            BuildWin7Tab(tabWin7);

            TabPage tabSettings = new TabPage("Настройки");
            tabSettings.Size = new Size(tabPageWidth, tabBodyHeight);
            tabSettings.Padding = new Padding(2);
            BuildSettingsTab(tabSettings);

            TabPage tabLog = new TabPage("Лог");
            tabLog.Size = new Size(tabPageWidth, tabBodyHeight);
            tabLog.Padding = new Padding(4);
            BuildLogTab(tabLog);

            _tabs.TabPages.Add(tabIiko);
            _tabs.TabPages.Add(tabRKeeper);
            _tabs.TabPages.Add(tabWin7);
            _tabs.TabPages.Add(tabSettings);
            _tabs.TabPages.Add(tabLog);

            Controls.Add(_tabs);
            Controls.Add(bottomPanel);
            Controls.Add(headerPanel);

            ResumeLayout(false);
        }

        private void BuildIikoTab(TabPage page)
        {
            int gw = page.Width - 10;
            int innerRight = gw - 8;

            // 1. R-Soft settings for iiko
            GroupBox grpRSoft = new GroupBox();
            grpRSoft.Text = "1. R-Soft";
            grpRSoft.Location = new Point(4, 2);
            grpRSoft.Size = new Size(gw, 65);
            grpRSoft.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;

            Label lblToken = new Label();
            lblToken.Text = "Token:";
            lblToken.Location = new Point(6, 18);
            lblToken.Size = new Size(40, 15);
            grpRSoft.Controls.Add(lblToken);

            _txtIikoMrcToken = new TextBox();
            _txtIikoMrcToken.Location = new Point(48, 15);
            _txtIikoMrcToken.Size = new Size(innerRight - 48, 20);
            _txtIikoMrcToken.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _toolTip.SetToolTip(_txtIikoMrcToken, "MrcToken для C:\\Program Files (x86)\\NM\\R-Soft\\appsettings.json");
            grpRSoft.Controls.Add(_txtIikoMrcToken);

            Label lblPin = new Label();
            lblPin.Text = "Pin:";
            lblPin.Location = new Point(6, 41);
            lblPin.Size = new Size(40, 15);
            grpRSoft.Controls.Add(lblPin);

            _txtIikoPin = new TextBox();
            _txtIikoPin.Location = new Point(48, 38);
            _txtIikoPin.Size = new Size(78, 20);
            _toolTip.SetToolTip(_txtIikoPin, "IikoPin — пароль кассира центральной доставки (по умолчанию 12344321)");
            grpRSoft.Controls.Add(_txtIikoPin);

            _btnUpdateIikoRSoftJson = new Button();
            _btnUpdateIikoRSoftJson.Text = "Обновить R-Soft JSON";
            _btnUpdateIikoRSoftJson.Location = new Point(132, 37);
            _btnUpdateIikoRSoftJson.Size = new Size(innerRight - 132, 22);
            _btnUpdateIikoRSoftJson.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _btnUpdateIikoRSoftJson.Click += delegate { StartUpdateIikoRSoftJsonOnly(); };
            grpRSoft.Controls.Add(_btnUpdateIikoRSoftJson);

            page.Controls.Add(grpRSoft);

            // 2. iiko Plugin settings
            GroupBox grpPlugin = new GroupBox();
            grpPlugin.Text = "2. Плагин iiko";
            grpPlugin.Location = new Point(4, 69);
            grpPlugin.Size = new Size(gw, 158);
            grpPlugin.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;

            int previewX = innerRight - 76;
            int verX = previewX - 3 - 42;
            int findX = verX - 3 - 50;

            _lblIikoDetectedVersion = new Label();
            _lblIikoDetectedVersion.Location = new Point(6, 17);
            _lblIikoDetectedVersion.Size = new Size(findX - 8, 15);
            _lblIikoDetectedVersion.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _lblIikoDetectedVersion.AutoEllipsis = true;
            _lblIikoDetectedVersion.Text = "Версия iiko ...";
            grpPlugin.Controls.Add(_lblIikoDetectedVersion);

            Button btnDetectIiko = new Button();
            btnDetectIiko.Text = "Найти";
            btnDetectIiko.Location = new Point(findX, 14);
            btnDetectIiko.Size = new Size(50, 20);
            btnDetectIiko.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnDetectIiko.Click += delegate { RefreshIikoVersionInfo(); };
            grpPlugin.Controls.Add(btnDetectIiko);

            _txtPluginVersion = new TextBox();
            _txtPluginVersion.Location = new Point(verX, 14);
            _txtPluginVersion.Size = new Size(42, 20);
            _txtPluginVersion.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _toolTip.SetToolTip(_txtPluginVersion, "Version плагина (например 1.0.1.8)");
            grpPlugin.Controls.Add(_txtPluginVersion);

            _cmbPreviewVersion = new ComboBox();
            _cmbPreviewVersion.Location = new Point(previewX, 14);
            _cmbPreviewVersion.Size = new Size(76, 21);
            _cmbPreviewVersion.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _cmbPreviewVersion.Items.AddRange(new object[] { "7", "9Preview4", "9Preview7", "9" });
            _toolTip.SetToolTip(_cmbPreviewVersion, "V{previewVersion}");
            grpPlugin.Controls.Add(_cmbPreviewVersion);

            int colSplitX = 172;
            int leftFieldW = colSplitX - 8 - 46;
            int rightComboX = colSplitX + 36;
            int rightComboW = innerRight - rightComboX;

            Label lblWpid = new Label();
            lblWpid.Text = "WPID:";
            lblWpid.Location = new Point(6, 40);
            lblWpid.Size = new Size(38, 15);
            grpPlugin.Controls.Add(lblWpid);

            _txtDefaultWpid = new TextBox();
            _txtDefaultWpid.Location = new Point(46, 37);
            _txtDefaultWpid.Size = new Size(leftFieldW, 20);
            grpPlugin.Controls.Add(_txtDefaultWpid);

            Label lblQrSize = new Label();
            lblQrSize.Text = "Size:";
            lblQrSize.Location = new Point(colSplitX, 40);
            lblQrSize.Size = new Size(34, 15);
            grpPlugin.Controls.Add(lblQrSize);

            _cmbQrSize = new ComboBox();
            _cmbQrSize.DropDownStyle = ComboBoxStyle.DropDownList;
            _cmbQrSize.Location = new Point(rightComboX, 37);
            _cmbQrSize.Size = new Size(rightComboW, 21);
            _cmbQrSize.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _cmbQrSize.Items.AddRange(new object[] { "tiny", "small", "normal", "large", "extralarge" });
            _cmbQrSize.SelectedIndexChanged += delegate { UpdateQrWarning(); };
            grpPlugin.Controls.Add(_cmbQrSize);

            Label lblCode = new Label();
            lblCode.Text = "Code:";
            lblCode.Location = new Point(6, 63);
            lblCode.Size = new Size(38, 15);
            grpPlugin.Controls.Add(lblCode);

            _txtDefaultCode = new TextBox();
            _txtDefaultCode.Location = new Point(46, 60);
            _txtDefaultCode.Size = new Size(leftFieldW, 20);
            grpPlugin.Controls.Add(_txtDefaultCode);

            Label lblQrCorr = new Label();
            lblQrCorr.Text = "Corr:";
            lblQrCorr.Location = new Point(colSplitX, 63);
            lblQrCorr.Size = new Size(34, 15);
            grpPlugin.Controls.Add(lblQrCorr);

            _cmbQrCorrection = new ComboBox();
            _cmbQrCorrection.DropDownStyle = ComboBoxStyle.DropDownList;
            _cmbQrCorrection.Location = new Point(rightComboX, 60);
            _cmbQrCorrection.Size = new Size(rightComboW, 21);
            _cmbQrCorrection.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _cmbQrCorrection.Items.AddRange(new object[] { "low", "medium", "high", "ultra" });
            _cmbQrCorrection.SelectedIndexChanged += delegate { UpdateQrWarning(); };
            grpPlugin.Controls.Add(_cmbQrCorrection);

            int rightCheckX = 142;
            int rightCheckW = innerRight - rightCheckX;

            _chkPrecheckEnabled = new CheckBox();
            _chkPrecheckEnabled.Text = "Печать на Пречек";
            _chkPrecheckEnabled.Location = new Point(6, 86);
            _chkPrecheckEnabled.Size = new Size(132, 18);
            grpPlugin.Controls.Add(_chkPrecheckEnabled);

            _chkUseGroupCode = new CheckBox();
            _chkUseGroupCode.Text = "Печатать Групповой код";
            _chkUseGroupCode.Location = new Point(rightCheckX, 86);
            _chkUseGroupCode.Size = new Size(rightCheckW, 18);
            _toolTip.SetToolTip(_chkUseGroupCode, "UseGroupCode — групповые чаевые (список официантов при сканировании)");
            grpPlugin.Controls.Add(_chkUseGroupCode);

            _chkFiscalEnabled = new CheckBox();
            _chkFiscalEnabled.Text = "Печать на Чек";
            _chkFiscalEnabled.Location = new Point(6, 107);
            _chkFiscalEnabled.Size = new Size(132, 18);
            grpPlugin.Controls.Add(_chkFiscalEnabled);

            _chkQrPayEnabled = new CheckBox();
            _chkQrPayEnabled.Text = "Печатать QR код оплаты";
            _chkQrPayEnabled.Location = new Point(rightCheckX, 107);
            _chkQrPayEnabled.Size = new Size(rightCheckW, 18);
            _toolTip.SetToolTip(_chkQrPayEnabled, "QrPayEnabled — включить оплату по QR-коду");
            grpPlugin.Controls.Add(_chkQrPayEnabled);

            _btnUpdateIikoPluginJson = new Button();
            _btnUpdateIikoPluginJson.Text = "Обновить плагин JSON";
            _btnUpdateIikoPluginJson.Location = new Point(6, 129);
            _btnUpdateIikoPluginJson.Size = new Size(166, 22);
            _btnUpdateIikoPluginJson.Click += delegate { StartUpdateIikoPluginJsonOnly(); };
            grpPlugin.Controls.Add(_btnUpdateIikoPluginJson);

            _lblQrWarning = new Label();
            _lblQrWarning.Location = new Point(178, 132);
            _lblQrWarning.Size = new Size(innerRight - 178, 15);
            _lblQrWarning.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _lblQrWarning.ForeColor = Color.Firebrick;
            _lblQrWarning.Visible = false;
            _lblQrWarning.Text = "! Малый QR + high/ultra";
            _toolTip.SetToolTip(_lblQrWarning, "Для tiny/small не следует указывать high/ultra — возможна ошибка распознавания QR-кода.");
            grpPlugin.Controls.Add(_lblQrWarning);

            page.Controls.Add(grpPlugin);

            // 3. Port reservation & Task Scheduler
            GroupBox grpSystemTools = new GroupBox();
            grpSystemTools.Text = "3. Порт и планировщик";
            grpSystemTools.Location = new Point(4, 231);
            grpSystemTools.Size = new Size(gw, 65);
            grpSystemTools.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;

            _chkReservePort = new CheckBox();
            _chkReservePort.Text = "Резерв порта:";
            _chkReservePort.Location = new Point(6, 17);
            _chkReservePort.Size = new Size(112, 18);
            _chkReservePort.Checked = true;
            _toolTip.SetToolTip(_chkReservePort, "Резервировать порт при установке");
            grpSystemTools.Controls.Add(_chkReservePort);

            _txtPort = new TextBox();
            _txtPort.Location = new Point(120, 15);
            _txtPort.Size = new Size(46, 20);
            grpSystemTools.Controls.Add(_txtPort);

            _btnReservePortNow = new Button();
            _btnReservePortNow.Text = "Резерв";
            _btnReservePortNow.Location = new Point(172, 14);
            _btnReservePortNow.Size = new Size(innerRight - 172, 21);
            _btnReservePortNow.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _toolTip.SetToolTip(_btnReservePortNow, "Зарезервировать порт сейчас");
            _btnReservePortNow.Click += delegate { RunReservePortOnly(); };
            grpSystemTools.Controls.Add(_btnReservePortNow);

            _chkIikoCreateTask = new CheckBox();
            _chkIikoCreateTask.Text = "Рестарт R-Soft в:";
            _chkIikoCreateTask.Location = new Point(6, 40);
            _chkIikoCreateTask.Size = new Size(112, 18);
            _chkIikoCreateTask.Checked = true;
            _toolTip.SetToolTip(_chkIikoCreateTask, "Создать задачу перезапуска служб NM SOFT и NM UPDATER");
            grpSystemTools.Controls.Add(_chkIikoCreateTask);

            _txtIikoTaskTime = new TextBox();
            _txtIikoTaskTime.Location = new Point(120, 38);
            _txtIikoTaskTime.Size = new Size(46, 20);
            grpSystemTools.Controls.Add(_txtIikoTaskTime);

            _btnIikoCreateTaskNow = new Button();
            _btnIikoCreateTaskNow.Text = "Создать задачу";
            _btnIikoCreateTaskNow.Location = new Point(172, 37);
            _btnIikoCreateTaskNow.Size = new Size(innerRight - 172, 21);
            _btnIikoCreateTaskNow.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _btnIikoCreateTaskNow.Click += delegate { RunCreateTaskOnly(_txtIikoTaskTime.Text.Trim()); };
            grpSystemTools.Controls.Add(_btnIikoCreateTaskNow);

            page.Controls.Add(grpSystemTools);

            // Action Buttons
            int cancelX = page.Width - 6 - 88;
            _btnIikoRunInstall = new Button();
            _btnIikoRunInstall.Text = "Установить iiko + R-Soft";
            _btnIikoRunInstall.Location = new Point(4, 300);
            _btnIikoRunInstall.Size = new Size(cancelX - 8, 25);
            _btnIikoRunInstall.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _btnIikoRunInstall.BackColor = Color.FromArgb(0, 120, 215);
            _btnIikoRunInstall.ForeColor = Color.White;
            _btnIikoRunInstall.FlatStyle = FlatStyle.Flat;
            _btnIikoRunInstall.Font = new Font(Font, FontStyle.Bold);
            _btnIikoRunInstall.Click += delegate { StartFullInstall(true); };
            page.Controls.Add(_btnIikoRunInstall);

            _btnIikoCancel = new Button();
            _btnIikoCancel.Text = "Отмена";
            _btnIikoCancel.Location = new Point(cancelX, 300);
            _btnIikoCancel.Size = new Size(88, 25);
            _btnIikoCancel.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _btnIikoCancel.Enabled = false;
            _btnIikoCancel.Click += delegate { RequestCancel(); };
            page.Controls.Add(_btnIikoCancel);
        }

        private void BuildRKeeperTab(TabPage page)
        {
            int gw = page.Width - 10;
            int innerRight = gw - 8;

            // 1. R-Soft settings for R-Keeper 7
            GroupBox grpRSoft = new GroupBox();
            grpRSoft.Text = "1. R-Soft";
            grpRSoft.Location = new Point(4, 2);
            grpRSoft.Size = new Size(gw, 134);
            grpRSoft.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;

            Label lblToken = new Label();
            lblToken.Text = "Token:";
            lblToken.Location = new Point(6, 18);
            lblToken.Size = new Size(46, 15);
            grpRSoft.Controls.Add(lblToken);

            _txtRkMrcToken = new TextBox();
            _txtRkMrcToken.Location = new Point(54, 15);
            _txtRkMrcToken.Size = new Size(innerRight - 54, 20);
            _txtRkMrcToken.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            grpRSoft.Controls.Add(_txtRkMrcToken);

            Label lblXml = new Label();
            lblXml.Text = "XmlUrl:";
            lblXml.Location = new Point(6, 41);
            lblXml.Size = new Size(46, 15);
            grpRSoft.Controls.Add(lblXml);

            _txtXmlInterface = new TextBox();
            _txtXmlInterface.Location = new Point(54, 38);
            _txtXmlInterface.Size = new Size(innerRight - 54, 20);
            _txtXmlInterface.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _toolTip.SetToolTip(_txtXmlInterface, "Параметр XmlInerface в appsettings.json");
            grpRSoft.Controls.Add(_txtXmlInterface);

            Label lblRkLogin = new Label();
            lblRkLogin.Text = "Login:";
            lblRkLogin.Location = new Point(6, 64);
            lblRkLogin.Size = new Size(46, 15);
            grpRSoft.Controls.Add(lblRkLogin);

            _txtUserLogin = new TextBox();
            _txtUserLogin.Location = new Point(54, 61);
            _txtUserLogin.Size = new Size(innerRight - 54, 20);
            _txtUserLogin.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            grpRSoft.Controls.Add(_txtUserLogin);

            Label lblRkPass = new Label();
            lblRkPass.Text = "Pass:";
            lblRkPass.Location = new Point(6, 87);
            lblRkPass.Size = new Size(46, 15);
            grpRSoft.Controls.Add(lblRkPass);

            _txtUserPassword = new TextBox();
            _txtUserPassword.Location = new Point(54, 84);
            _txtUserPassword.Size = new Size(innerRight - 54, 20);
            _txtUserPassword.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            grpRSoft.Controls.Add(_txtUserPassword);

            _btnUpdateRkRSoftJson = new Button();
            _btnUpdateRkRSoftJson.Text = "Обновить R-Soft JSON";
            _btnUpdateRkRSoftJson.Location = new Point(6, 107);
            _btnUpdateRkRSoftJson.Size = new Size(innerRight - 6, 22);
            _btnUpdateRkRSoftJson.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _btnUpdateRkRSoftJson.Click += delegate { StartUpdateRKeeperRSoftJsonOnly(); };
            grpRSoft.Controls.Add(_btnUpdateRkRSoftJson);

            page.Controls.Add(grpRSoft);

            // 2. Task Scheduler for R-Keeper 7
            GroupBox grpTask = new GroupBox();
            grpTask.Text = "2. Планировщик (NM SOFT, NM UPDATER)";
            grpTask.Location = new Point(4, 140);
            grpTask.Size = new Size(gw, 44);
            grpTask.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;

            _chkRkCreateTask = new CheckBox();
            _chkRkCreateTask.Text = "Рестарт R-Soft в:";
            _chkRkCreateTask.Location = new Point(6, 17);
            _chkRkCreateTask.Size = new Size(112, 18);
            _chkRkCreateTask.Checked = true;
            grpTask.Controls.Add(_chkRkCreateTask);

            _txtRkTaskTime = new TextBox();
            _txtRkTaskTime.Location = new Point(120, 15);
            _txtRkTaskTime.Size = new Size(46, 20);
            grpTask.Controls.Add(_txtRkTaskTime);

            _btnRkCreateTaskNow = new Button();
            _btnRkCreateTaskNow.Text = "Создать задачу";
            _btnRkCreateTaskNow.Location = new Point(172, 14);
            _btnRkCreateTaskNow.Size = new Size(innerRight - 172, 21);
            _btnRkCreateTaskNow.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _btnRkCreateTaskNow.Click += delegate { RunCreateTaskOnly(_txtRkTaskTime.Text.Trim()); };
            grpTask.Controls.Add(_btnRkCreateTaskNow);

            page.Controls.Add(grpTask);

            // Action Buttons
            int rkCancelX = page.Width - 6 - 88;
            _btnRkRunInstall = new Button();
            _btnRkRunInstall.Text = "Установить R-Keeper 7";
            _btnRkRunInstall.Location = new Point(4, 190);
            _btnRkRunInstall.Size = new Size(rkCancelX - 8, 25);
            _btnRkRunInstall.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _btnRkRunInstall.BackColor = Color.FromArgb(0, 120, 215);
            _btnRkRunInstall.ForeColor = Color.White;
            _btnRkRunInstall.FlatStyle = FlatStyle.Flat;
            _btnRkRunInstall.Font = new Font(Font, FontStyle.Bold);
            _btnRkRunInstall.Click += delegate { StartFullInstall(false); };
            page.Controls.Add(_btnRkRunInstall);

            _btnRkCancel = new Button();
            _btnRkCancel.Text = "Отмена";
            _btnRkCancel.Location = new Point(rkCancelX, 190);
            _btnRkCancel.Size = new Size(88, 25);
            _btnRkCancel.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _btnRkCancel.Enabled = false;
            _btnRkCancel.Click += delegate { RequestCancel(); };
            page.Controls.Add(_btnRkCancel);
        }

        private void BuildWin7Tab(TabPage page)
        {
            int gw = page.Width - 10; // 306

            _lblWin7ArchHint = new Label();
            _lblWin7ArchHint.Location = new Point(4, 4);
            _lblWin7ArchHint.Size = new Size(gw, 15);
            _lblWin7ArchHint.Font = new Font(Font, FontStyle.Bold);
            _lblWin7ArchHint.ForeColor = Color.DarkBlue;
            page.Controls.Add(_lblWin7ArchHint);

            Label lblDir = new Label();
            lblDir.Text = "Папка:";
            lblDir.Location = new Point(4, 24);
            lblDir.Size = new Size(44, 15);
            page.Controls.Add(lblDir);

            int rightEdge = page.Width - 6;

            _txtWin7DownloadDir = new TextBox();
            _txtWin7DownloadDir.Location = new Point(50, 21);
            _txtWin7DownloadDir.Size = new Size(rightEdge - 50 - 66, 20);
            _txtWin7DownloadDir.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            page.Controls.Add(_txtWin7DownloadDir);

            Button btnBrowse = new Button();
            btnBrowse.Text = "Обзор";
            btnBrowse.Location = new Point(rightEdge - 62, 20);
            btnBrowse.Size = new Size(62, 22);
            btnBrowse.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnBrowse.Click += delegate
            {
                using (FolderBrowserDialog fbd = new FolderBrowserDialog())
                {
                    fbd.SelectedPath = _txtWin7DownloadDir.Text;
                    if (fbd.ShowDialog() == DialogResult.OK)
                        _txtWin7DownloadDir.Text = fbd.SelectedPath;
                }
            };
            page.Controls.Add(btnBrowse);

            _grpWin7x64 = new GroupBox();
            _grpWin7x64.Text = "[Win7x64]";
            _grpWin7x64.Location = new Point(4, 46);
            _grpWin7x64.Size = new Size(gw, 80);
            _grpWin7x64.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            page.Controls.Add(_grpWin7x64);

            _grpWin7x32 = new GroupBox();
            _grpWin7x32.Text = "[Win7x32]";
            _grpWin7x32.Location = new Point(4, 130);
            _grpWin7x32.Size = new Size(gw, 80);
            _grpWin7x32.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            page.Controls.Add(_grpWin7x32);

            _btnWin7SelectCurrent = new Button();
            _btnWin7SelectCurrent.Text = "Своя ОС";
            _btnWin7SelectCurrent.Location = new Point(4, 216);
            _btnWin7SelectCurrent.Size = new Size(98, 24);
            _btnWin7SelectCurrent.Click += delegate { SelectWin7ByCurrentArch(); };
            page.Controls.Add(_btnWin7SelectCurrent);

            _btnWin7SelectAll = new Button();
            _btnWin7SelectAll.Text = "Все";
            _btnWin7SelectAll.Location = new Point(108, 216);
            _btnWin7SelectAll.Size = new Size(98, 24);
            _btnWin7SelectAll.Click += delegate
            {
                for (int i = 0; i < _win7Checkboxes.Count; i++) _win7Checkboxes[i].CheckBox.Checked = true;
            };
            page.Controls.Add(_btnWin7SelectAll);

            _btnWin7Clear = new Button();
            _btnWin7Clear.Text = "Сброс";
            _btnWin7Clear.Location = new Point(212, 216);
            _btnWin7Clear.Size = new Size(98, 24);
            _btnWin7Clear.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _btnWin7Clear.Click += delegate
            {
                for (int i = 0; i < _win7Checkboxes.Count; i++) _win7Checkboxes[i].CheckBox.Checked = false;
            };
            page.Controls.Add(_btnWin7Clear);

            _btnWin7DownloadOnly = new Button();
            _btnWin7DownloadOnly.Text = "Скачать";
            _btnWin7DownloadOnly.Location = new Point(4, 245);
            _btnWin7DownloadOnly.Size = new Size(118, 25);
            _btnWin7DownloadOnly.Click += delegate { StartWin7Task(false); };
            page.Controls.Add(_btnWin7DownloadOnly);

            _btnWin7DownloadAndInstall = new Button();
            _btnWin7DownloadAndInstall.Text = "Скачать и установить";
            _btnWin7DownloadAndInstall.Location = new Point(128, 245);
            _btnWin7DownloadAndInstall.Size = new Size(182, 25);
            _btnWin7DownloadAndInstall.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _btnWin7DownloadAndInstall.BackColor = Color.FromArgb(0, 120, 215);
            _btnWin7DownloadAndInstall.ForeColor = Color.White;
            _btnWin7DownloadAndInstall.FlatStyle = FlatStyle.Flat;
            _btnWin7DownloadAndInstall.Font = new Font(Font, FontStyle.Bold);
            _btnWin7DownloadAndInstall.Click += delegate { StartWin7Task(true); };
            page.Controls.Add(_btnWin7DownloadAndInstall);
        }

        private void BuildSettingsTab(TabPage page)
        {
            int gw = page.Width - 10; // 306

            Label lblRemote = new Label();
            lblRemote.Text = "Git:";
            lblRemote.Location = new Point(4, 8);
            lblRemote.Size = new Size(26, 15);
            page.Controls.Add(lblRemote);

            _txtRemoteUrl = new TextBox();
            _txtRemoteUrl.Location = new Point(32, 5);
            _txtRemoteUrl.Size = new Size(page.Width - 6 - 32 - 82, 20);
            _txtRemoteUrl.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            page.Controls.Add(_txtRemoteUrl);

            _btnSyncRemoteIni = new Button();
            _btnSyncRemoteIni.Text = "Из Git";
            _btnSyncRemoteIni.Location = new Point(page.Width - 6 - 78, 4);
            _btnSyncRemoteIni.Size = new Size(78, 22);
            _btnSyncRemoteIni.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _btnSyncRemoteIni.Click += delegate { SyncRemoteSettingsManual(); };
            page.Controls.Add(_btnSyncRemoteIni);

            _btnReloadLocalIni = new Button();
            _btnReloadLocalIni.Text = "Обновить ini";
            _btnReloadLocalIni.Location = new Point(4, 30);
            _btnReloadLocalIni.Size = new Size(106, 22);
            _btnReloadLocalIni.Click += delegate
            {
                _settings.LoadLocalOrEmbedded(_logger);
                _lblSettingsSource.Text = "ini: лок.";
                ApplySettingsToUi();
            };
            page.Controls.Add(_btnReloadLocalIni);

            _btnOpenIniFile = new Button();
            _btnOpenIniFile.Text = "Открыть ini";
            _btnOpenIniFile.Location = new Point(114, 30);
            _btnOpenIniFile.Size = new Size(102, 22);
            _btnOpenIniFile.Click += delegate
            {
                if (File.Exists(_settings.LocalPath))
                    Process.Start("notepad.exe", "\"" + _settings.LocalPath + "\"");
            };
            page.Controls.Add(_btnOpenIniFile);

            _btnOpenLogsDir = new Button();
            _btnOpenLogsDir.Text = "Логи";
            _btnOpenLogsDir.Location = new Point(220, 30);
            _btnOpenLogsDir.Size = new Size(90, 22);
            _btnOpenLogsDir.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _btnOpenLogsDir.Click += delegate
            {
                string logDir = _logger != null && !string.IsNullOrEmpty(_logger.LogFilePath)
                    ? Path.GetDirectoryName(_logger.LogFilePath)
                    : AppDomain.CurrentDomain.BaseDirectory;
                if (Directory.Exists(logDir))
                    Process.Start("explorer.exe", "\"" + logDir + "\"");
            };
            page.Controls.Add(_btnOpenLogsDir);

            _txtIniPreview = new TextBox();
            _txtIniPreview.Location = new Point(4, 57);
            _txtIniPreview.Size = new Size(gw, page.Height - 62);
            _txtIniPreview.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            _txtIniPreview.Multiline = true;
            _txtIniPreview.ReadOnly = true;
            _txtIniPreview.ScrollBars = ScrollBars.Both;
            _txtIniPreview.WordWrap = false;
            _txtIniPreview.Font = new Font("Consolas", 7.5F);
            page.Controls.Add(_txtIniPreview);
        }

        private void BuildLogTab(TabPage page)
        {
            Button btnCopyLog = new Button();
            btnCopyLog.Text = "Копировать лог";
            btnCopyLog.Location = new Point(4, 4);
            btnCopyLog.Size = new Size(120, 22);
            btnCopyLog.Click += delegate
            {
                if (_txtFullLog != null && !string.IsNullOrEmpty(_txtFullLog.Text))
                    Clipboard.SetText(_txtFullLog.Text);
            };
            page.Controls.Add(btnCopyLog);

            Button btnClearLog = new Button();
            btnClearLog.Text = "Очистить лог";
            btnClearLog.Location = new Point(130, 4);
            btnClearLog.Size = new Size(110, 22);
            btnClearLog.Click += delegate
            {
                if (_txtFullLog != null) _txtFullLog.Clear();
            };
            page.Controls.Add(btnClearLog);

            _txtFullLog = new TextBox();
            _txtFullLog.Location = new Point(4, 30);
            _txtFullLog.Size = new Size(page.Width - 8, page.Height - 34);
            _txtFullLog.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            _txtFullLog.Multiline = true;
            _txtFullLog.ReadOnly = true;
            _txtFullLog.ScrollBars = ScrollBars.Vertical;
            _txtFullLog.WordWrap = true;
            _txtFullLog.BackColor = Color.FromArgb(24, 24, 28);
            _txtFullLog.ForeColor = Color.FromArgb(220, 230, 220);
            _txtFullLog.Font = new Font("Consolas", 7.75F);
            page.Controls.Add(_txtFullLog);
        }

        private void InitializeState()
        {
            _logger = new Logger("logs", AppendLogSafe);
            _logger.Info("Запуск NetmonetInstaller. ОС: " + SystemHelper.GetOsDescription());

            _settings.LoadLocalOrEmbedded(_logger);
            _logger.InitLogFile(_settings.LogsDir);

            if (!string.IsNullOrEmpty(_settings.RemoteSettingsUrl))
            {
                bool synced = _settings.TrySyncFromRemote(_logger);
                _lblSettingsSource.Text = synced ? "ini: Git" : "ini: лок.";
            }
            else
            {
                _lblSettingsSource.Text = "ini: лок.";
            }

            ApplySettingsToUi();
            RefreshSystemStatusHeader();
        }

        private void RefreshSystemStatusHeader()
        {
            _lblHeaderInfo.Text = SystemHelper.GetOsDescription();

            bool hasRuntime6 = SystemHelper.IsRegistryUninstallKeyPresent(_settings.DotNet6RegKey);
            if (hasRuntime6)
            {
                _lblRuntimeStatus.Text = ".NET Desktop Runtime 6.0.16 (x86): OK";
                _lblRuntimeStatus.ForeColor = Color.DarkGreen;
            }
            else
            {
                _lblRuntimeStatus.Text = ".NET Desktop Runtime 6.0.16 (x86): не найден (будет установлен)";
                _lblRuntimeStatus.ForeColor = Color.DarkOrange;
            }
        }

        private void ApplySettingsToUi()
        {
            _txtIikoPin.Text = _settings.DefaultIikoPin;
            _txtXmlInterface.Text = _settings.DefaultRKeeperXmlInterfaceUrl;
            _txtUserLogin.Text = _settings.DefaultRKeeperUserLogin;
            _txtUserPassword.Text = _settings.DefaultRKeeperUserPassword;

            _txtPluginVersion.Text = _settings.IikoPluginVersion;
            _cmbPreviewVersion.Items.Clear();
            List<string> previewVersions = _settings.GetAvailablePreviewVersions();
            for (int i = 0; i < previewVersions.Count; i++)
                _cmbPreviewVersion.Items.Add(previewVersions[i]);

            SelectComboValue(_cmbQrSize, _settings.DefaultQrSize);
            SelectComboValue(_cmbQrCorrection, _settings.DefaultQrCorrection);
            _chkUseGroupCode.Checked = _settings.DefaultUseGroupCode;
            _chkQrPayEnabled.Checked = _settings.DefaultQrPayEnabled;
            _chkPrecheckEnabled.Checked = _settings.DefaultPrecheckEnabled;
            _chkFiscalEnabled.Checked = _settings.DefaultFiscalChequeEnabled;

            _txtPort.Text = _settings.DefaultPort.ToString();
            _txtIikoTaskTime.Text = _settings.TaskDefaultTime;
            _txtRkTaskTime.Text = _settings.TaskDefaultTime;

            _txtRemoteUrl.Text = _settings.RemoteSettingsUrl;
            _txtIniPreview.Text = SettingsManager.NormalizeToCrLf(_settings.RawContent ?? "");
            _txtIniPreview.SelectionStart = 0;
            _txtIniPreview.SelectionLength = 0;

            if (string.IsNullOrEmpty(_txtWin7DownloadDir.Text))
                _txtWin7DownloadDir.Text = _settings.DownloadTempDir;

            PopulateWin7Checkboxes();
            RefreshIikoVersionInfo();
            UpdateQrWarning();
        }

        private void PopulateWin7Checkboxes()
        {
            _win7Checkboxes.Clear();
            PopulateWin7Group(_grpWin7x64, "x64", _settings.GetWin7x64Components());
            PopulateWin7Group(_grpWin7x32, "x86", _settings.GetWin7x32Components());

            bool is64 = SystemHelper.IsOs64Bit();
            _lblWin7ArchHint.Text = "ОС: " + (is64 ? "x64 ([Win7x64])" : "x86 ([Win7x32])");
            SelectWin7ByCurrentArch();
        }

        private void PopulateWin7Group(GroupBox group, string arch, List<IniSectionEntry> entries)
        {
            if (group == null) return;
            group.Controls.Clear();

            int y = 16;
            for (int i = 0; i < entries.Count; i++)
            {
                IniSectionEntry entry = entries[i];
                CheckBox chk = new CheckBox();
                chk.Text = entry.Key;
                chk.Location = new Point(6, y);
                chk.Size = new Size(group.Width - 14, 19);
                chk.AutoEllipsis = true;
                chk.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
                _toolTip.SetToolTip(chk, entry.Value);
                group.Controls.Add(chk);

                Win7CheckboxBinding binding = new Win7CheckboxBinding();
                binding.CheckBox = chk;
                binding.Arch = arch;
                binding.Key = entry.Key;
                binding.Url = entry.Value;
                _win7Checkboxes.Add(binding);

                y += 20;
            }
        }

        private void SelectWin7ByCurrentArch()
        {
            string targetArch = SystemHelper.IsOs64Bit() ? "x64" : "x86";
            for (int i = 0; i < _win7Checkboxes.Count; i++)
            {
                _win7Checkboxes[i].CheckBox.Checked = (_win7Checkboxes[i].Arch == targetArch);
            }
        }

        private void RefreshIikoVersionInfo()
        {
            string raw = SystemHelper.GetExeVersion(_settings.IikoFrontExePath);
            if (string.IsNullOrEmpty(raw))
            {
                _lblIikoDetectedVersion.Text = "iikoFront не найден";
                _lblIikoDetectedVersion.ForeColor = Color.DarkOrange;
                if (_cmbPreviewVersion.Items.Count > 0)
                    _cmbPreviewVersion.SelectedIndex = _cmbPreviewVersion.Items.Count - 1;
                else if (string.IsNullOrEmpty(_cmbPreviewVersion.Text))
                    _cmbPreviewVersion.Text = "9";
                return;
            }

            string pluginVer, previewVer, normalized;
            if (_settings.ResolveIikoPluginForFileVersion(raw, out pluginVer, out previewVer, out normalized))
            {
                _lblIikoDetectedVersion.Text = "Версия iiko " + raw;
                _lblIikoDetectedVersion.ForeColor = Color.DarkGreen;
                _toolTip.SetToolTip(_lblIikoDetectedVersion, "Обнаружена версия iiko " + raw + " -> WebServer.Netmonet." + pluginVer + ".V" + previewVer);
                _txtPluginVersion.Text = pluginVer;
                SetComboTextOrSelect(_cmbPreviewVersion, previewVer);
                _logger.Info("Определена версия iiko: " + raw + " -> WebServer.Netmonet." + pluginVer + ".V" + previewVer);
            }
            else
            {
                _lblIikoDetectedVersion.Text = "Версия iiko " + raw;
                _lblIikoDetectedVersion.ForeColor = Color.Firebrick;
                _toolTip.SetToolTip(_lblIikoDetectedVersion, "Правило для версии " + raw + " не найдено, выберите V вручную");
            }
        }

        private static void SetComboTextOrSelect(ComboBox cmb, string value)
        {
            for (int i = 0; i < cmb.Items.Count; i++)
            {
                if (string.Equals(cmb.Items[i].ToString(), value, StringComparison.OrdinalIgnoreCase))
                {
                    cmb.SelectedIndex = i;
                    return;
                }
            }
            cmb.SelectedIndex = -1;
            cmb.Text = value ?? "";
        }

        private void UpdateQrWarning()
        {
            string size = _cmbQrSize.SelectedItem as string ?? "";
            string corr = _cmbQrCorrection.SelectedItem as string ?? "";
            bool isSmall = (size == "tiny" || size == "small");
            bool isHighCorr = (corr == "high" || corr == "ultra");
            _lblQrWarning.Visible = isSmall && isHighCorr;
        }

        private static void SelectComboValue(ComboBox cmb, string val)
        {
            if (string.IsNullOrEmpty(val))
            {
                if (cmb.Items.Count > 0) cmb.SelectedIndex = 0;
                return;
            }
            for (int i = 0; i < cmb.Items.Count; i++)
            {
                if (string.Equals(cmb.Items[i].ToString(), val, StringComparison.OrdinalIgnoreCase))
                {
                    cmb.SelectedIndex = i;
                    return;
                }
            }
            if (cmb.Items.Count > 0) cmb.SelectedIndex = 0;
        }

        private InstallOptions CollectIikoOptionsFromUi(bool validatePort)
        {
            InstallOptions opt = new InstallOptions();
            opt.IsIiko = true;
            opt.MrcToken = _txtIikoMrcToken.Text.Trim();
            opt.IikoPin = _txtIikoPin.Text.Trim();

            opt.PluginVersion = _txtPluginVersion.Text.Trim();
            opt.PreviewVersion = _cmbPreviewVersion.Text.Trim();
            opt.DefaultWpid = _txtDefaultWpid.Text.Trim();
            opt.DefaultCode = _txtDefaultCode.Text.Trim();
            opt.QrSize = _cmbQrSize.SelectedItem as string ?? "small";
            opt.QrCorrection = _cmbQrCorrection.SelectedItem as string ?? "low";
            opt.UseGroupCode = _chkUseGroupCode.Checked;
            opt.QrPayEnabled = _chkQrPayEnabled.Checked;
            opt.PrecheckEnabled = _chkPrecheckEnabled.Checked;
            opt.FiscalChequeEnabled = _chkFiscalEnabled.Checked;

            int port;
            if (int.TryParse(_txtPort.Text.Trim(), out port) && port > 0 && port <= 65535)
            {
                opt.Port = port;
            }
            else if (validatePort)
            {
                throw new InvalidOperationException("Укажите корректный порт (1..65535).");
            }
            else
            {
                opt.Port = _settings.DefaultPort;
            }

            opt.ReservePort = _chkReservePort.Checked;
            opt.CreateScheduledTask = _chkIikoCreateTask.Checked;
            opt.ScheduledTaskTime = _txtIikoTaskTime.Text.Trim();
            return opt;
        }

        private InstallOptions CollectRKeeperOptionsFromUi()
        {
            InstallOptions opt = new InstallOptions();
            opt.IsIiko = false;
            opt.MrcToken = _txtRkMrcToken.Text.Trim();
            opt.XmlInterfaceUrl = _txtXmlInterface.Text.Trim();
            opt.UserLogin = _txtUserLogin.Text.Trim();
            opt.UserPassword = _txtUserPassword.Text.Trim();
            opt.Port = _settings.DefaultPort;
            opt.ReservePort = false;
            opt.CreateScheduledTask = _chkRkCreateTask.Checked;
            opt.ScheduledTaskTime = _txtRkTaskTime.Text.Trim();
            return opt;
        }

        private void StartFullInstall(bool isIiko)
        {
            if (_isBusy) return;

            InstallOptions options;
            try
            {
                options = isIiko ? CollectIikoOptionsFromUi(true) : CollectRKeeperOptionsFromUi();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Ошибка параметров", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (string.IsNullOrEmpty(options.MrcToken))
            {
                DialogResult res = MessageBox.Show(
                    this,
                    "Поле MrcToken не заполнено. Продолжить установку с пустым токеном?",
                    "Предупреждение",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question);
                if (res != DialogResult.Yes) return;
            }

            string title = isIiko ? "Установка (iiko + R-Soft)" : "Установка (R-Keeper 7)";
            RunBackgroundWork(title, delegate
            {
                InstallWorkflow.RunFullInstall(
                    _settings,
                    options,
                    _logger,
                    UpdateProgressSafe,
                    delegate { return _cancelRequested; });
            }, true);
        }

        private void StartUpdateIikoRSoftJsonOnly()
        {
            if (_isBusy) return;
            InstallOptions options = CollectIikoOptionsFromUi(false);
            RunBackgroundWork("Обновление R-Soft JSON (iiko)", delegate
            {
                UpdateProgressSafe(50, "Обновление appsettings.json R-Soft...");
                InstallWorkflow.UpdateRSoftAppSettingsOnly(_settings, options, _logger);
                UpdateProgressSafe(100, "appsettings.json R-Soft обновлен.");
            }, false);
        }

        private void StartUpdateIikoPluginJsonOnly()
        {
            if (_isBusy) return;
            InstallOptions options;
            try
            {
                options = CollectIikoOptionsFromUi(true);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Ошибка параметров", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            RunBackgroundWork("Обновление плагина JSON", delegate
            {
                UpdateProgressSafe(50, "Обновление appsettings.json плагина iiko...");
                InstallWorkflow.UpdateIikoPluginAppSettingsOnly(_settings, options, _logger);
                UpdateProgressSafe(100, "appsettings.json плагина iiko обновлен.");
            }, false);
        }

        private void StartUpdateRKeeperRSoftJsonOnly()
        {
            if (_isBusy) return;
            InstallOptions options = CollectRKeeperOptionsFromUi();
            RunBackgroundWork("Обновление R-Soft JSON (R-Keeper 7)", delegate
            {
                UpdateProgressSafe(50, "Обновление appsettings.json R-Soft...");
                InstallWorkflow.UpdateRSoftAppSettingsOnly(_settings, options, _logger);
                UpdateProgressSafe(100, "appsettings.json R-Soft обновлен.");
            }, false);
        }

        private void RunReservePortOnly()
        {
            if (_isBusy) return;
            int port;
            if (!int.TryParse(_txtPort.Text.Trim(), out port) || port <= 0 || port > 65535)
            {
                MessageBox.Show(this, "Укажите корректный порт (1..65535).", "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            RunBackgroundWork("Резерв порта " + port, delegate
            {
                UpdateProgressSafe(40, "Резервирование порта " + port + "...");
                SystemHelper.ReservePort(
                    port,
                    _settings.ReserveUrlAcl,
                    _settings.CreateFirewallRule,
                    _settings.FirewallRuleNameTemplate,
                    _logger);
                UpdateProgressSafe(100, "Порт " + port + " зарезервирован.");
            }, false);
        }

        private void RunCreateTaskOnly(string taskTime)
        {
            if (_isBusy) return;
            RunBackgroundWork("Планировщик задач", delegate
            {
                UpdateProgressSafe(40, "Создание задания в планировщике...");
                SystemHelper.CreateRSoftRestartScheduledTask(
                    _settings.RSoftInstallDir,
                    _settings.TaskRestartScriptName,
                    _settings.TaskName,
                    _settings.TaskScheduleType,
                    taskTime,
                    _settings.RSoftServices,
                    _logger);
                UpdateProgressSafe(100, "Задание в планировщике создано.");
            }, false);
        }

        private void StartWin7Task(bool installAfterDownload)
        {
            if (_isBusy) return;

            List<Win7ComponentItem> selected = new List<Win7ComponentItem>();
            for (int i = 0; i < _win7Checkboxes.Count; i++)
            {
                if (_win7Checkboxes[i].CheckBox.Checked)
                    selected.Add(new Win7ComponentItem(_win7Checkboxes[i].Key, _win7Checkboxes[i].Url));
            }

            if (selected.Count == 0)
            {
                MessageBox.Show(this, "Выберите хотя бы один компонент.", "Внимание", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            string targetDir = _txtWin7DownloadDir.Text.Trim();
            if (string.IsNullOrEmpty(targetDir))
                targetDir = _settings.DownloadTempDir;

            RunBackgroundWork(installAfterDownload ? "Установка компонентов Win7" : "Загрузка компонентов Win7", delegate
            {
                InstallWorkflow.ProcessWin7Components(
                    selected,
                    targetDir,
                    installAfterDownload,
                    _logger,
                    UpdateProgressSafe,
                    delegate { return _cancelRequested; });
            }, false);
        }

        private void SyncRemoteSettingsManual()
        {
            if (_isBusy) return;
            string url = _txtRemoteUrl.Text.Trim();
            _settings.SaveRemoteSettingsUrl(url);

            RunBackgroundWork("Загрузка settings.ini из Git", delegate
            {
                UpdateProgressSafe(30, "Загрузка settings.ini...");
                bool ok = _settings.TrySyncFromRemote(_logger);
                BeginInvoke(new Action(delegate
                {
                    _lblSettingsSource.Text = ok ? "ini: Git" : "ini: ошибка";
                    ApplySettingsToUi();
                }));
                UpdateProgressSafe(100, ok ? "settings.ini обновлен." : "Ошибка загрузки settings.ini.");
            }, false);
        }

        private void RequestCancel()
        {
            _cancelRequested = true;
            _logger.Warn("Запрошена отмена текущей операции...");
        }

        private void RunBackgroundWork(string title, ThreadStart work, bool refreshHeaderAfter)
        {
            _isBusy = true;
            _cancelRequested = false;
            SetControlsEnabled(false);
            _progressBar.Value = 0;

            Thread t = new Thread(delegate()
            {
                bool ok = false;
                string errMsg = null;
                try
                {
                    work();
                    ok = true;
                }
                catch (OperationCanceledException)
                {
                    errMsg = "Операция отменена пользователем.";
                    _logger.Warn(errMsg);
                }
                catch (Exception ex)
                {
                    errMsg = ex.Message;
                    _logger.Error("Ошибка при выполнении [" + title + "]", ex);
                }

                BeginInvoke(new Action(delegate
                {
                    _isBusy = false;
                    SetControlsEnabled(true);
                    if (refreshHeaderAfter)
                        RefreshSystemStatusHeader();

                    if (ok)
                    {
                        _lblStatus.Text = title + " — готово.";
                    }
                    else
                    {
                        _lblStatus.Text = "Ошибка: " + errMsg;
                        MessageBox.Show(this, errMsg, title, MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                }));
            });
            t.IsBackground = true;
            t.Start();
        }

        private void SetControlsEnabled(bool enabled)
        {
            _btnIikoRunInstall.Enabled = enabled;
            _btnUpdateIikoRSoftJson.Enabled = enabled;
            _btnUpdateIikoPluginJson.Enabled = enabled;
            _btnReservePortNow.Enabled = enabled;
            _btnIikoCreateTaskNow.Enabled = enabled;
            _btnIikoCancel.Enabled = !enabled;

            _btnRkRunInstall.Enabled = enabled;
            _btnUpdateRkRSoftJson.Enabled = enabled;
            _btnRkCreateTaskNow.Enabled = enabled;
            _btnRkCancel.Enabled = !enabled;

            _btnWin7DownloadOnly.Enabled = enabled;
            _btnWin7DownloadAndInstall.Enabled = enabled;
            _btnSyncRemoteIni.Enabled = enabled;
        }

        private void AppendLogSafe(string line)
        {
            if (IsDisposed) return;
            if (InvokeRequired)
            {
                BeginInvoke(new Action<string>(AppendLogSafe), line);
                return;
            }
            if (_txtFullLog != null)
            {
                _txtFullLog.AppendText(line + Environment.NewLine);
                _txtFullLog.SelectionStart = _txtFullLog.TextLength;
                _txtFullLog.ScrollToCaret();
            }
        }

        private void UpdateProgressSafe(int percent, string statusText)
        {
            if (IsDisposed) return;
            if (InvokeRequired)
            {
                BeginInvoke(new Action<int, string>(UpdateProgressSafe), percent, statusText);
                return;
            }
            _progressBar.Value = Math.Max(0, Math.Min(100, percent));
            _lblStatus.Text = statusText;
        }
    }
}
