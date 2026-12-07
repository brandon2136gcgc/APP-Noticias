// Instalador de Noticias Tech: un solo .exe que lleva dentro NoticiasTech.exe.
// Instala para el usuario actual (no pide administrador): %LOCALAPPDATA%\Programs\NoticiasTech
// La version (clase Ver) la genera Compilar.ps1 a partir de NoticiasTech.cs.
// Modo sin ventanas:  Instalador-NoticiasTech-vX.Y.exe /silencioso [/sinescritorio] [/inicio]
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Instalador de Noticias Tech")]
[assembly: AssemblyProduct("Noticias Tech")]

namespace NoticiasTechInstalador
{
    static class Setup
    {
        public const string AppName = "Noticias Tech";
        public const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\NoticiasTech";
        public const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

        public static string Dir
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Programs\NoticiasTech"); }
        }
        public static string Exe { get { return Path.Combine(Dir, "NoticiasTech.exe"); } }
        public static string StartLnk { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), AppName + ".lnk"); } }
        public static string DeskLnk { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), AppName + ".lnk"); } }

        public static string InstalledVersion()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(UninstallKey))
                    return k == null ? null : k.GetValue("DisplayVersion") as string;
            }
            catch { return null; }
        }

        static void Shortcut(string lnk, string target, string dir)
        {
            Type t = Type.GetTypeFromProgID("WScript.Shell");
            object sh = Activator.CreateInstance(t);
            try
            {
                object sc = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, sh, new object[] { lnk });
                Type st = sc.GetType();
                st.InvokeMember("TargetPath", BindingFlags.SetProperty, null, sc, new object[] { target });
                st.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, sc, new object[] { dir });
                st.InvokeMember("Description", BindingFlags.SetProperty, null, sc, new object[] { "Noticias de tecnología en un solo lugar" });
                st.InvokeMember("IconLocation", BindingFlags.SetProperty, null, sc, new object[] { target + ",0" });
                st.InvokeMember("Save", BindingFlags.InvokeMethod, null, sc, null);
                Marshal.FinalReleaseComObject(sc);
            }
            finally { Marshal.FinalReleaseComObject(sh); }
        }

        static void CloseRunning()
        {
            foreach (Process p in Process.GetProcessesByName("NoticiasTech"))
            {
                try
                {
                    if (!string.Equals(p.MainModule.FileName, Exe, StringComparison.OrdinalIgnoreCase)) continue;
                    p.CloseMainWindow();
                    if (!p.WaitForExit(2500)) { p.Kill(); p.WaitForExit(3000); }
                }
                catch { }
            }
        }

        // Devuelve null si todo salio bien, o el texto del error.
        public static string Install(bool desktop, bool autoStart, Action<string> step)
        {
            try
            {
                step("Cerrando la versión anterior…");
                CloseRunning();

                step("Copiando el programa…");
                Directory.CreateDirectory(Dir);
                byte[] data;
                using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("NoticiasTech.exe"))
                {
                    if (s == null) return "El instalador está incompleto (no trae el programa).";
                    data = new byte[s.Length];
                    int off = 0;
                    while (off < data.Length)
                    {
                        int n = s.Read(data, off, data.Length - off);
                        if (n <= 0) break;
                        off += n;
                    }
                }
                Exception last = null;
                for (int i = 0; i < 8; i++)
                {
                    try { File.WriteAllBytes(Exe, data); last = null; break; }
                    catch (Exception ex) { last = ex; Thread.Sleep(600); }
                }
                if (last != null) return "No se pudo copiar el programa: " + last.Message;

                step("Creando accesos directos…");
                Shortcut(StartLnk, Exe, Dir);
                if (desktop) Shortcut(DeskLnk, Exe, Dir);

                step("Registrando el programa…");
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(UninstallKey))
                {
                    k.SetValue("DisplayName", AppName);
                    k.SetValue("DisplayVersion", Ver.V);
                    k.SetValue("Publisher", "Noticias Tech");
                    k.SetValue("InstallLocation", Dir);
                    k.SetValue("DisplayIcon", Exe + ",0");
                    k.SetValue("UninstallString", "\"" + Exe + "\" /desinstalar");
                    k.SetValue("QuietUninstallString", "\"" + Exe + "\" /desinstalar /silencioso");
                    k.SetValue("NoModify", 1, RegistryValueKind.DWord);
                    k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                    k.SetValue("EstimatedSize", Math.Max(1, data.Length / 1024), RegistryValueKind.DWord);
                    k.SetValue("InstallDate", DateTime.Now.ToString("yyyyMMdd"));
                }
                if (autoStart)
                    using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKey))
                        k.SetValue("NoticiasTech", "\"" + Exe + "\" /min");
                return null;
            }
            catch (Exception ex) { return ex.Message; }
        }
    }

    class SetupForm : Form
    {
        static Color Hex(int rgb) { return Color.FromArgb(255, (rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255); }
        static readonly Color Bg = Hex(0x0E1116), Card = Hex(0x181D25), Text1 = Hex(0xE9EDF2), Dim = Hex(0x97A1AF), Accent = Hex(0x4DA3FF);

        readonly CheckBox chkDesk = new CheckBox(), chkStart = new CheckBox(), chkOpen = new CheckBox();
        readonly Button btn = new Button(), btnCancel = new Button();
        readonly Label status = new Label();
        bool done;

        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int val, int size);

        Label L(string text, float size, Color c, bool bold, int x, int y, int w, int h)
        {
            Label l = new Label();
            l.Text = text; l.ForeColor = c; l.BackColor = Color.Transparent;
            l.Font = new Font(bold ? "Segoe UI Semibold" : "Segoe UI", size);
            l.SetBounds(x, y, w, h);
            Controls.Add(l);
            return l;
        }

        void Check(CheckBox c, string text, bool on, int y)
        {
            c.Text = text; c.Checked = on; c.ForeColor = Text1; c.BackColor = Color.Transparent;
            c.Font = new Font("Segoe UI", 9.75f);
            c.SetBounds(28, y, 440, 26);
            Controls.Add(c);
        }

        void Style(Button b, string text, bool primary, int x)
        {
            b.Text = text; b.FlatStyle = FlatStyle.Flat; b.FlatAppearance.BorderSize = 0;
            b.BackColor = primary ? Accent : Card; b.ForeColor = primary ? Hex(0x06121F) : Text1;
            b.Font = new Font("Segoe UI Semibold", 9.75f);
            b.SetBounds(x, 292, 140, 38);
            b.Cursor = Cursors.Hand;
            Controls.Add(b);
        }

        public SetupForm()
        {
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            Text = "Instalar Noticias Tech " + Ver.V;
            ClientSize = new Size(500, 350);
            FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Bg;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            PictureBox pic = new PictureBox();
            pic.SetBounds(28, 24, 48, 48); pic.SizeMode = PictureBoxSizeMode.Zoom;
            try { pic.Image = new Icon(Icon, 48, 48).ToBitmap(); } catch { }
            Controls.Add(pic);
            L("Noticias Tech", 16f, Text1, true, 88, 20, 380, 32);
            L("Versión " + Ver.V, 9.75f, Dim, false, 90, 52, 380, 22);

            string prev = Setup.InstalledVersion();
            string msg = prev == null
                ? "Se instalará para tu usuario de Windows. No necesita permisos de administrador."
                : (prev == Ver.V ? "Ya tienes instalada la versión " + prev + ". Se volverá a instalar."
                                 : "Tienes instalada la versión " + prev + ". Se actualizará a la " + Ver.V + " conservando tus noticias y ajustes.");
            L(msg, 9.75f, Text1, false, 28, 92, 444, 42);
            L("Carpeta: " + Setup.Dir, 8.5f, Dim, false, 28, 136, 444, 20).AutoEllipsis = true;

            Check(chkDesk, "Crear acceso directo en el escritorio", true, 168);
            Check(chkStart, "Iniciar con Windows (queda en la bandeja y avisa de noticias)", false, 196);
            Check(chkOpen, "Abrir Noticias Tech al terminar", true, 224);

            status.ForeColor = Dim; status.BackColor = Color.Transparent; status.Font = new Font("Segoe UI", 9f);
            status.SetBounds(28, 258, 444, 22);
            Controls.Add(status);

            Style(btnCancel, "Cancelar", false, 180);
            Style(btn, prev != null && prev != Ver.V ? "Actualizar" : "Instalar", true, 332);
            btnCancel.Click += delegate { Close(); };
            btn.Click += delegate { if (done) Close(); else Run(); };
            AcceptButton = btn;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try { int v = 1; DwmSetWindowAttribute(Handle, 20, ref v, 4); } catch { }
        }

        void Run()
        {
            btn.Enabled = false; btnCancel.Enabled = false;
            chkDesk.Enabled = false; chkStart.Enabled = false; chkOpen.Enabled = false;
            bool desk = chkDesk.Checked, start = chkStart.Checked, open = chkOpen.Checked;
            Thread t = new Thread(delegate()
            {
                string err = Setup.Install(desk, start, delegate(string s) { try { BeginInvoke((MethodInvoker)delegate { status.Text = s; }); } catch { } });
                try
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        if (err != null)
                        {
                            status.ForeColor = Hex(0xFF8A8A);
                            status.Text = "No se pudo instalar.";
                            MessageBox.Show(this, err, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
                            btn.Enabled = true; btnCancel.Enabled = true;
                            chkDesk.Enabled = true; chkStart.Enabled = true; chkOpen.Enabled = true;
                            return;
                        }
                        done = true;
                        status.ForeColor = Hex(0x8CE04A);
                        status.Text = "Noticias Tech " + Ver.V + " quedó instalada.";
                        btn.Text = "Cerrar"; btn.Enabled = true;
                        if (open) { try { Process.Start(Setup.Exe); } catch { } Close(); }
                    });
                }
                catch { }
            });
            t.IsBackground = true;
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
        }
    }

    static class Program
    {
        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();

        [STAThread]
        static int Main(string[] args)
        {
            bool silent = false, desktop = true, autoStart = false;
            foreach (string a in args)
            {
                string x = a.ToLowerInvariant();
                if (x == "/silencioso") silent = true;
                else if (x == "/sinescritorio") desktop = false;
                else if (x == "/inicio") autoStart = true;
            }
            if (silent) return Setup.Install(desktop, autoStart, delegate(string s) { }) == null ? 0 : 1;

            try { SetProcessDPIAware(); } catch { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new SetupForm());
            return 0;
        }
    }
}
