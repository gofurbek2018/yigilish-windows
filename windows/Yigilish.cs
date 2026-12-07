using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;


[assembly: AssemblyTitle("Yig‘ilish")]
[assembly: AssemblyProduct("Yig‘ilish")]
[assembly: AssemblyCompany("Yig‘ilish")]
[assembly: AssemblyDescription("Yig‘ilish video uchrashuvlari")]
[assembly: AssemblyVersion("1.5.0.0")]
[assembly: AssemblyFileVersion("1.5.0.0")]

internal sealed class MeetingWindow : Form
{
    private static readonly Uri PublicOrigin = new Uri("https://suhbat.umarkaz.uz/");
    private static readonly Uri AlternateOrigin = new Uri("https://yigilish.umarkaz.uz/");
    private static readonly Uri LocalOrigin = new Uri("https://localhost:8743/");
    private static readonly Regex RoomCode = new Regex("^(?:taklif/)?(uchrashuv-[a-f0-9]{32})$", RegexOptions.IgnoreCase);
    private static readonly string Profile = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Yigilish");
    private static readonly string NetworkPreference = Path.Combine(Profile, "network.txt");

    private readonly Panel body = new Panel();
    private readonly Panel home = new Panel();
    private readonly WebView2 meeting = new WebView2();
    private readonly Label status = new Label();
    private readonly TextBox roomInput = new TextBox();
    private readonly ComboBox network = new ComboBox();
    private readonly Button copy = new DesktopStyle.ActionButton("Havolani nusxalash", 166, false);
    private readonly FlowLayoutPanel actions = new FlowLayoutPanel();
    private Uri currentRoom;
    private bool ready;
    private readonly string launchLink;

    [DllImport("dwmapi.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    [STAThread]
    private static void Main(string[] args)
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        using (var window = new MeetingWindow(args.Length == 1 ? args[0] : null))
        {
            Application.Run(window);
        }
    }

    private MeetingWindow(string launchLink)
    {
        this.launchLink = launchLink;
        Text = "Yig‘ilish";
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96, 96);
        Font = new Font("Segoe UI", 10);
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(1130, 720);
        MinimumSize = new Size(560, 565);
        BackColor = DesktopStyle.Background;
        ForeColor = DesktopStyle.Text;

        body.Dock = DockStyle.Fill;
        Controls.Add(body);

        var toolbar = new Panel { Dock = DockStyle.Top, Height = 66, BackColor = DesktopStyle.Surface };
        Controls.Add(toolbar);
        var logo = new PictureBox { Location = new Point(24, 15), Size = new Size(36, 36), SizeMode = PictureBoxSizeMode.Zoom };
        var logoImage = Icon.ToBitmap();
        logo.Image = logoImage;
        logo.Disposed += (sender, args) => logoImage.Dispose();
        toolbar.Controls.Add(logo);
        var brand = DesktopStyle.Label("Yig‘ilish", 16, DesktopStyle.Text, true);
        brand.Location = new Point(68, 18);
        toolbar.Controls.Add(brand);
        actions.Dock = DockStyle.Right;
        actions.Width = 310;
        actions.FlowDirection = FlowDirection.RightToLeft;
        actions.WrapContents = false;
        actions.Padding = new Padding(10, 8, 10, 0);
        actions.Visible = false;
        toolbar.Controls.Add(actions);
        copy.Enabled = false;
        copy.Click += (sender, args) => CopyInvite();
        var back = new DesktopStyle.ActionButton("Bosh sahifa", 106, false);
        back.Click += (sender, args) => ReturnHome();
        actions.Controls.Add(copy);
        actions.Controls.Add(back);

        meeting.Dock = DockStyle.Fill;
        meeting.DefaultBackgroundColor = DesktopStyle.Background;
        meeting.Visible = false;
        body.Controls.Add(meeting);
        home.Dock = DockStyle.Fill;
        body.Controls.Add(home);
        BuildHome();
        Shown += InitializeMeeting;
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        int enabled = 1;
        if (DwmSetWindowAttribute(Handle, 20, ref enabled, sizeof(int)) != 0)
            DwmSetWindowAttribute(Handle, 19, ref enabled, sizeof(int));
    }

    private void BuildHome()
    {
        var card = new DesktopStyle.SurfacePanel(DesktopStyle.Surface, 22) { Size = new Size(435, 398) };
        var cover = new DesktopStyle.MeetingCover();
        home.Controls.Add(cover);
        home.Controls.Add(card);
        Action center = () => {
            int margin = Math.Max(16, card.Width / 14);
            int gap = Math.Max(14, card.Width / 19);
            int y = Math.Max(12, (home.ClientSize.Height - card.Height) / 2);
            int photoWidth = Math.Min(card.Width * 6 / 5, home.ClientSize.Width - card.Width - gap - 2 * margin);
            bool showCover = photoWidth >= card.Width * 2 / 3;
            cover.Visible = showCover;
            int width = card.Width + (showCover ? gap + photoWidth : 0);
            int x = Math.Max(10, (home.ClientSize.Width - width) / 2);
            card.Location = new Point(x, y);
            if (showCover) cover.SetBounds(x + card.Width + gap, y, photoWidth, card.Height);
        };
        home.Resize += (sender, args) => center();
        home.VisibleChanged += (sender, args) => center();
        center();

        var title = DesktopStyle.Label("Uchrashuvga kirish", 22, DesktopStyle.Text, true);
        title.Location = new Point(27, 29);
        card.Controls.Add(title);
        var subtitle = DesktopStyle.Label("Taklif havolasi yoki xona kodini kiriting.", 10, DesktopStyle.Muted);
        subtitle.Location = new Point(29, 78);
        card.Controls.Add(subtitle);

        var inputLabel = DesktopStyle.Label("Taklif havolasi yoki xona kodi", 10, DesktopStyle.Text, true);
        inputLabel.Location = new Point(29, 125);
        card.Controls.Add(inputLabel);
        var field = new DesktopStyle.SurfacePanel(DesktopStyle.Field, 9) { Location = new Point(29, 151), Size = new Size(376, 46) };
        roomInput.BorderStyle = BorderStyle.None;
        roomInput.BackColor = DesktopStyle.Field;
        roomInput.ForeColor = DesktopStyle.Text;
        roomInput.SetBounds(12, 12, 260, 24);
        roomInput.AccessibleName = inputLabel.Text;
        roomInput.MaxLength = 350;
        roomInput.TabIndex = 0;
        field.Controls.Add(roomInput);
        var paste = new DesktopStyle.ActionButton("Joylash", 77, false) { Location = new Point(289, 6), Height = 34, TabIndex = 1 };
        paste.Click += (sender, args) => PasteInvite();
        field.Controls.Add(paste);
        card.Controls.Add(field);

        var serverLabel = DesktopStyle.Label("Server", 10, DesktopStyle.Text, true);
        serverLabel.Location = new Point(29, 217);
        card.Controls.Add(serverLabel);
        network.DropDownStyle = ComboBoxStyle.DropDownList;
        network.FlatStyle = FlatStyle.Flat;
        network.DrawMode = DrawMode.OwnerDrawFixed;
        network.BackColor = DesktopStyle.Field;
        network.ForeColor = DesktopStyle.Text;
        network.ItemHeight = 26;
        network.AccessibleName = "Server";
        network.TabIndex = 2;
        network.DrawItem += (sender, args) => {
            var fill = (args.State & DrawItemState.Selected) == 0 ? DesktopStyle.Field : DesktopStyle.Surface;
            using (var brush = new SolidBrush(fill)) args.Graphics.FillRectangle(brush, args.Bounds);
            if (args.Index >= 0)
                TextRenderer.DrawText(args.Graphics, network.GetItemText(network.Items[args.Index]), network.Font,
                    Rectangle.Inflate(args.Bounds, -6, 0), DesktopStyle.Text,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            args.DrawFocusRectangle();
        };
        network.Items.AddRange(new object[] { "Internet · suhbat.umarkaz.uz", "Ichki tarmoq · localhost" });
        try { network.SelectedIndex = File.Exists(NetworkPreference) && File.ReadAllText(NetworkPreference) == "lan" ? 1 : 0; }
        catch (IOException) { network.SelectedIndex = 0; }
        catch (UnauthorizedAccessException) { network.SelectedIndex = 0; }
        network.SelectedIndexChanged += (sender, args) => {
            try
            {
                Directory.CreateDirectory(Profile);
                File.WriteAllText(NetworkPreference, network.SelectedIndex == 1 ? "lan" : "internet");
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        };
        network.SetBounds(29, 242, 376, 36);
        card.Controls.Add(network);

        var join = new DesktopStyle.ActionButton("Uchrashuvga qo‘shilish   →", 376, true) {
            Location = new Point(29, 294), Height = 47, TabIndex = 3
        };
        join.Click += (sender, args) => JoinMeeting();
        roomInput.KeyDown += (sender, args) => {
            if (args.KeyCode != Keys.Enter) return;
            args.SuppressKeyPress = true;
            JoinMeeting();
        };
        card.Controls.Add(join);
        status.SetBounds(29, 350, 376, 44);
        status.ForeColor = Color.FromArgb(255, 205, 177);
        card.Controls.Add(status);
        AcceptButton = join;
    }

    private Uri SelectedOrigin { get { return network.SelectedIndex == 1 ? LocalOrigin : PublicOrigin; } }

    private void PasteInvite()
    {
        try
        {
            var text = Clipboard.GetText().Trim();
            if (text.Length <= roomInput.MaxLength) roomInput.Text = text;
            roomInput.Focus();
        }
        catch (ExternalException)
        {
            status.Text = "Nusxalangan havolani o‘qib bo‘lmadi.";
        }
    }

    private async void InitializeMeeting(object sender, EventArgs args)
    {
        try
        {
            var profile = Path.Combine(Profile, "WebView2");
            var environment = await CoreWebView2Environment.CreateAsync(null, profile);
            if (IsDisposed) return;
            await meeting.EnsureCoreWebView2Async(environment);
            meeting.CoreWebView2.Settings.AreDevToolsEnabled = false;
            meeting.CoreWebView2.Settings.IsStatusBarEnabled = false;
            meeting.CoreWebView2.Settings.IsWebMessageEnabled = false;
            meeting.CoreWebView2.NavigationStarting += (view, nav) => {
                Uri target;
                if (nav.Uri == "about:blank") return;
                nav.Cancel = !Uri.TryCreate(nav.Uri, UriKind.Absolute, out target) || !Allowed(target);
            };
            meeting.CoreWebView2.NewWindowRequested += (view, popup) => { popup.Handled = true; };
            meeting.CoreWebView2.NavigationCompleted += (view, navigation) => {
                if (currentRoom != null && !navigation.IsSuccess &&
                    navigation.WebErrorStatus != CoreWebView2WebErrorStatus.OperationCanceled)
                {
                    var host = currentRoom.Host;
                    ReturnHome();
                    status.Text = host + " ochilmadi. Tarmoq aloqasi va HTTPS sertifikatini tekshiring.";
                }
            };
            ready = true;
            status.Text = "";
            if (!string.IsNullOrWhiteSpace(launchLink))
            {
                roomInput.Text = launchLink;
                JoinMeeting();
            }
        }
        catch (Exception error)
        {
            if (!IsDisposed) status.Text = "WebView2 ishga tushmadi (0x" + error.HResult.ToString("X8") + ").";
        }
    }

    private static bool Allowed(Uri url)
    {
        if (!url.IsAbsoluteUri || url.Scheme != Uri.UriSchemeHttps || url.UserInfo.Length != 0) return false;
        var authority = url.GetLeftPart(UriPartial.Authority);
        return string.Equals(authority, PublicOrigin.GetLeftPart(UriPartial.Authority), StringComparison.OrdinalIgnoreCase)
            || string.Equals(authority, AlternateOrigin.GetLeftPart(UriPartial.Authority), StringComparison.OrdinalIgnoreCase)
            || string.Equals(authority, LocalOrigin.GetLeftPart(UriPartial.Authority), StringComparison.OrdinalIgnoreCase);
    }

    private void JoinMeeting()
    {
        Uri room = ResolveInvitation(roomInput.Text.Trim(), SelectedOrigin);
        if (room == null)
        {
            status.Text = "Yig‘ilish havolasini yoki xona kodini kiriting.";
            roomInput.Focus();
            return;
        }
        OpenMeeting(room);
    }

    private static Uri ResolveInvitation(string code, Uri origin)
    {
        Uri link;
        if (Uri.TryCreate(code, UriKind.Absolute, out link))
        {
            if (Allowed(link))
            {
                origin = new Uri(link.GetLeftPart(UriPartial.Authority) + "/");
                code = Uri.UnescapeDataString(link.AbsolutePath.Trim('/'));
            }
            else if (link.Scheme == "yigilish" && link.Host == "join" && link.IsDefaultPort &&
                     link.UserInfo.Length == 0 && link.Fragment.Length == 0 &&
                     (link.Query == "?server=lan" || link.Query == "?server=public"))
            {
                origin = link.Query == "?server=lan" ? LocalOrigin : PublicOrigin;
                code = link.AbsolutePath.Trim('/');
            }
        }
        var room = RoomCode.Match(code);
        return room.Success ? new Uri(origin, "taklif/" + room.Groups[1].Value.ToLowerInvariant()) : null;
    }

    private void OpenMeeting(Uri room)
    {
        if (!ready)
        {
            if (status.Text.Length == 0) status.Text = "Uchrashuv oynasi yuklanmoqda. Yana bir marta bosing.";
            return;
        }
        status.Text = "";
        currentRoom = room;
        actions.Visible = true;
        copy.Enabled = true;
        home.Visible = false;
        meeting.Visible = true;
        meeting.BringToFront();
        meeting.CoreWebView2.Navigate(new UriBuilder(room) { Query = "web=1" }.Uri.AbsoluteUri);
    }

    private void ReturnHome()
    {
        if (currentRoom == null) return;
        currentRoom = null;
        actions.Visible = false;
        copy.Enabled = false;
        copy.Text = "Havolani nusxalash";
        meeting.CoreWebView2.Navigate("about:blank");
        meeting.Visible = false;
        home.Visible = true;
        home.BringToFront();
        roomInput.Focus();
    }

    private void CopyInvite()
    {
        if (currentRoom == null) return;
        try
        {
            Clipboard.SetText(currentRoom.AbsoluteUri);
            copy.Text = "Nusxalandi";
        }
        catch (System.Runtime.InteropServices.ExternalException)
        {
            copy.Text = "Qayta urinib ko‘ring";
        }
    }
}

