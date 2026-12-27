// Noticias Tech - lector de noticias de tecnologia (RSS/Atom) en un solo .exe
// Se compila con el csc de .NET Framework (solo C# 5). Ver Compilar.ps1
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using System.Xml;
using Microsoft.Win32;

[assembly: AssemblyTitle("Noticias Tech")]
[assembly: AssemblyProduct("Noticias Tech")]
[assembly: AssemblyDescription("Noticias de tecnologia de muchas fuentes en un solo lugar")]
// La version se sube SOLO aqui (Publicar.ps1 la lee de esta linea)
[assembly: AssemblyFileVersion("1.20")]
[assembly: AssemblyVersion("1.0.0.0")]

namespace NoticiasTech
{
    // ------------------------------------------------------------------ modelo
    public class Source
    {
        public string Name, Url, Cat, Lang;
        public string Kind;   // null = RSS/Atom; "epic" = listado de juegos gratis de Epic Games
        public bool Enabled = true, Custom;
        public string Status = "Sin consultar";
        public int Count = -1;
    }

    public class Article
    {
        public string K;    // clave (enlace normalizado)
        public string T;    // titulo
        public string L;    // enlace
        public string S;    // resumen
        public string Src;  // fuente
        public string C;    // categoria
        public string Lg;   // idioma: es / en
        public string I;    // imagen
        public long D;      // fecha de publicacion (ticks UTC)
        public long F;      // primera vez vista (ticks UTC)
        public string TE;   // titulo traducido al espanol (solo fuentes en ingles)
        public string SE;   // resumen traducido
        [ScriptIgnore] public string N; // texto normalizado para buscar
    }

    public class Settings
    {
        public int RefreshMin = 30;
        public string Lang = "todos";
        public bool KeepInTray = false;
        public bool Translate = true;
        public long LastClosed = 0;
        public string AzKey = "";       // clave del traductor de Azure, cifrada para esta cuenta de Windows
        public string AzRegion = "";
        public long TrBlockedUntil = 0;   // el traductor de Google limito esta red hasta entonces (ticks UTC)
        public int TrWaitMin = 0;
        public List<string> Disabled = new List<string>();
        public List<string> Read = new List<string>();
    }

    static class Cats
    {
        public const string IA = "IA", Cel = "Celulares", Hw = "Hardware PC", Sw = "Software",
            Juegos = "Videojuegos", Gratis = "Juegos gratis", Seg = "Seguridad", Oficial = "Oficial", Gen = "General";
        public static readonly string[] All = { Gratis, Juegos, Cel, IA, Hw, Sw, Seg, Oficial, Gen };   // orden en que se muestran las secciones
    }

    static class Paths
    {
        public static string Dir
        {
            get
            {
                // NOTICIASTECH_DATOS: carpeta de datos aparte, para probar sin tocar los datos reales
                string d = Environment.GetEnvironmentVariable("NOTICIASTECH_DATOS");
                if (string.IsNullOrEmpty(d)) d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NoticiasTech");
                if (!Directory.Exists(d)) Directory.CreateDirectory(d);
                return d;
            }
        }
        public static string Articles { get { return Path.Combine(Dir, "noticias.json"); } }
        public static string Config { get { return Path.Combine(Dir, "config.json"); } }
        public static string Extra { get { return Path.Combine(Dir, "fuentes-propias.txt"); } }
    }

    // ------------------------------------------------------------------ fuentes
    static class Sources
    {
        static void A(List<Source> l, string name, string url, string cat, string lang)
        {
            l.Add(new Source { Name = name, Url = url, Cat = cat, Lang = lang });
        }

        public static List<Source> Default()
        {
            var l = new List<Source>();
            // ---- Espanol
            A(l, "Xataka", "https://www.xataka.com/feedburner.xml", Cats.Gen, "es");
            A(l, "Xataka Móvil", "https://www.xatakamovil.com/feedburner.xml", Cats.Cel, "es");
            A(l, "Applesfera", "https://www.applesfera.com/feedburner.xml", Cats.Gen, "es");
            A(l, "Genbeta", "https://www.genbeta.com/feedburner.xml", Cats.Sw, "es");
            A(l, "3DJuegos", "https://www.3djuegos.com/feedburner.xml", Cats.Juegos, "es");
            A(l, "Hipertextual", "https://hipertextual.com/feed", Cats.Gen, "es");
            A(l, "El Chapuzas Informático", "https://elchapuzasinformatico.com/feed/", Cats.Hw, "es");
            A(l, "HardZone", "https://hardzone.es/feed/", Cats.Hw, "es");
            A(l, "Profesional Review", "https://www.profesionalreview.com/feed/", Cats.Hw, "es");
            A(l, "MuyComputer", "https://www.muycomputer.com/feed/", Cats.Gen, "es");
            A(l, "MuySeguridad", "https://www.muyseguridad.net/feed/", Cats.Seg, "es");
            A(l, "MuyLinux", "https://www.muylinux.com/feed/", Cats.Sw, "es");
            A(l, "Andro4all", "https://andro4all.com/feed", Cats.Cel, "es");
            A(l, "Computer Hoy", "https://computerhoy.20minutos.es/rss", Cats.Gen, "es");
            A(l, "WWWhat's new", "https://wwwhatsnew.com/feed/", Cats.Gen, "es");
            A(l, "FayerWayer", "https://www.fayerwayer.com/arc/outboundfeeds/rss/?outputType=xml", Cats.Gen, "es");
            A(l, "Enter.co", "https://www.enter.co/feed/", Cats.Gen, "es");
            A(l, "ADSLZone", "https://www.adslzone.net/feed/", Cats.Gen, "es");
            A(l, "RedesZone", "https://www.redeszone.net/feed/", Cats.Seg, "es");
            A(l, "SoftZone", "https://www.softzone.es/feed/", Cats.Sw, "es");
            A(l, "MovilZona", "https://www.movilzona.es/feed/", Cats.Cel, "es");
            A(l, "Omicrono", "https://www.elespanol.com/rss/omicrono/", Cats.Gen, "es");
            A(l, "Vandal", "https://vandal.elespanol.com/xml.cgi", Cats.Juegos, "es");
            A(l, "Vida Extra", "https://www.vidaextra.com/feedburner.xml", Cats.Juegos, "es");
            A(l, "HobbyConsolas", "https://www.hobbyconsolas.com/rss", Cats.Juegos, "es");
            // ---- Juegos gratis (Steam, Epic Games, GOG y similares)
            A(l, "Epic Games (gratis)", "https://store-site-backend-static.ak.epicgames.com/freeGamesPromotions?locale=es-ES&country=CO&allowCountries=CO", Cats.Gratis, "es");
            l[l.Count - 1].Kind = "epic";
            A(l, "3DJuegos (juegos gratis)", "https://www.3djuegos.com/tag/juegos-gratis/rss2.xml", Cats.Gratis, "es");
            A(l, "GamerPower (Steam, Epic, GOG…)", "https://www.gamerpower.com/rss/giveaways", Cats.Gratis, "en");
            A(l, "Steam: Free Games Finders", "https://steamcommunity.com/groups/freegamesfinders/rss/", Cats.Gratis, "en");
            A(l, "IndieGameBundles", "https://www.indiegamebundles.com/feed/", Cats.Juegos, "en");
            A(l, "Microsiervos", "https://www.microsiervos.com/index.xml", Cats.Gen, "es");
            A(l, "El País Tecnología", "https://feeds.elpais.com/mrss-s/pages/ep/site/elpais.com/section/tecnologia/portada", Cats.Gen, "es");
            A(l, "Pisapapeles", "https://pisapapeles.net/feed/", Cats.Cel, "es");
            A(l, "Teknófilo", "https://www.teknofilo.com/feed/", Cats.Cel, "es");
            A(l, "Linux Adictos", "https://www.linuxadictos.com/feed", Cats.Sw, "es");
            A(l, "WIRED en español", "https://es.wired.com/feed/rss", Cats.Gen, "es");
            A(l, "Gizmodo en español", "https://es.gizmodo.com/rss", Cats.Gen, "es");
            A(l, "Xataka (IA)", "https://www.xataka.com/categoria/robotica-e-ia/rss2.xml", Cats.IA, "es");
            A(l, "La Vanguardia Tecnología", "https://www.lavanguardia.com/rss/tecnologia.xml", Cats.Gen, "es");
            A(l, "20minutos Tecnología", "https://www.20minutos.es/rss/tecnologia/", Cats.Gen, "es");
            A(l, "Tecnología (El Tiempo)", "https://www.eltiempo.com/rss/tecnosfera.xml", Cats.Gen, "es");
            A(l, "DPL News", "https://dplnews.com/feed/", Cats.Gen, "es");
            A(l, "IGN España", "https://es.ign.com/feed.xml", Cats.Juegos, "es");
            A(l, "Bit Life Media", "https://bitlifemedia.com/feed/", Cats.Seg, "es");
            A(l, "Tecnología (Infobae)", "https://www.infobae.com/arc/outboundfeeds/rss/category/tecno/?outputType=xml", Cats.Gen, "es");
            // ---- Ingles
            A(l, "The Verge", "https://www.theverge.com/rss/index.xml", Cats.Gen, "en");
            A(l, "The Verge (AI)", "https://www.theverge.com/rss/ai-artificial-intelligence/index.xml", Cats.IA, "en");
            A(l, "Ars Technica", "https://feeds.arstechnica.com/arstechnica/index", Cats.Gen, "en");
            A(l, "TechCrunch", "https://techcrunch.com/feed/", Cats.Gen, "en");
            A(l, "TechCrunch (AI)", "https://techcrunch.com/category/artificial-intelligence/feed/", Cats.IA, "en");
            A(l, "Engadget", "https://www.engadget.com/rss.xml", Cats.Gen, "en");
            A(l, "WIRED", "https://www.wired.com/feed/rss", Cats.Gen, "en");
            A(l, "Tom's Hardware", "https://www.tomshardware.com/feeds/all", Cats.Hw, "en");
            A(l, "TechPowerUp", "https://www.techpowerup.com/rss/news", Cats.Hw, "en");
            A(l, "Wccftech", "https://wccftech.com/feed/", Cats.Hw, "en");
            A(l, "KitGuru", "https://www.kitguru.net/feed/", Cats.Hw, "en");
            A(l, "NotebookCheck", "https://www.notebookcheck.net/News.152.100.html", Cats.Hw, "en");
            A(l, "PC Gamer", "https://www.pcgamer.com/rss/", Cats.Juegos, "en");
            A(l, "GSMArena", "https://www.gsmarena.com/rss-news-reviews.php3", Cats.Cel, "en");
            A(l, "Android Authority", "https://www.androidauthority.com/feed/", Cats.Cel, "en");
            A(l, "Android Police", "https://www.androidpolice.com/feed/", Cats.Cel, "en");
            A(l, "9to5Google", "https://9to5google.com/feed/", Cats.Cel, "en");
            A(l, "9to5Mac", "https://9to5mac.com/feed/", Cats.Cel, "en");
            A(l, "MacRumors", "https://feeds.macrumors.com/MacRumors-All", Cats.Gen, "en");
            A(l, "PhoneArena", "https://www.phonearena.com/feed", Cats.Cel, "en");
            A(l, "SamMobile", "https://www.sammobile.com/feed/", Cats.Cel, "en");
            A(l, "XDA", "https://www.xda-developers.com/feed/", Cats.Gen, "en");
            A(l, "Tom's Guide", "https://www.tomsguide.com/feeds/all", Cats.Gen, "en");
            A(l, "TechRadar", "https://www.techradar.com/rss", Cats.Gen, "en");
            A(l, "The Register", "https://www.theregister.com/headlines.atom", Cats.Gen, "en");
            A(l, "BleepingComputer", "https://www.bleepingcomputer.com/feed/", Cats.Seg, "en");
            A(l, "The Hacker News", "https://feeds.feedburner.com/TheHackersNews", Cats.Seg, "en");
            A(l, "SecurityWeek", "https://www.securityweek.com/feed/", Cats.Seg, "en");
            A(l, "Windows Central", "https://www.windowscentral.com/feeds/all", Cats.Sw, "en");
            A(l, "Neowin", "https://www.neowin.net/news/rss/", Cats.Sw, "en");
            A(l, "Phoronix", "https://www.phoronix.com/rss.php", Cats.Sw, "en");
            A(l, "OMG! Ubuntu", "https://www.omgubuntu.co.uk/feed", Cats.Sw, "en");
            A(l, "How-To Geek", "https://www.howtogeek.com/feed/", Cats.Sw, "en");
            A(l, "Hacker News", "https://hnrss.org/frontpage", Cats.Gen, "en");
            A(l, "Slashdot", "https://rss.slashdot.org/Slashdot/slashdotMain", Cats.Gen, "en");
            A(l, "MIT Technology Review", "https://www.technologyreview.com/feed/", Cats.Gen, "en");
            A(l, "The Decoder", "https://the-decoder.com/feed/", Cats.IA, "en");
            A(l, "OpenAI", "https://openai.com/news/rss.xml", Cats.IA, "en");
            A(l, "Google AI", "https://blog.google/technology/ai/rss/", Cats.IA, "en");
            A(l, "Google DeepMind", "https://deepmind.google/blog/rss.xml", Cats.IA, "en");
            A(l, "Hugging Face", "https://huggingface.co/blog/feed.xml", Cats.IA, "en");
            A(l, "NVIDIA Blog", "https://blogs.nvidia.com/feed/", Cats.IA, "en");
            A(l, "MarkTechPost", "https://www.marktechpost.com/feed/", Cats.IA, "en");
            A(l, "Simon Willison", "https://simonwillison.net/atom/everything/", Cats.IA, "en");
            A(l, "IGN", "https://feeds.feedburner.com/ign/all", Cats.Juegos, "en");
            A(l, "Steam (noticias)", "https://store.steampowered.com/feeds/news.xml", Cats.Juegos, "en");
            A(l, "PlayStation Blog", "https://blog.playstation.com/feed/", Cats.Juegos, "en");
            A(l, "Xbox Wire", "https://news.xbox.com/en-us/feed/", Cats.Juegos, "en");
            A(l, "Eurogamer", "https://www.eurogamer.net/feed", Cats.Juegos, "en");
            A(l, "CNET", "https://www.cnet.com/rss/news/", Cats.Gen, "en");
            A(l, "ZDNet", "https://www.zdnet.com/news/rss.xml", Cats.Gen, "en");
            A(l, "Digital Trends", "https://www.digitaltrends.com/feed/", Cats.Gen, "en");
            // Fuentes oficiales de fabricantes: sus noticias van siempre a la seccion "Oficial"
            A(l, "Samsung Newsroom Colombia", "https://news.samsung.com/co/feed", Cats.Oficial, "es");
            A(l, "Samsung Newsroom Latinoamérica", "https://news.samsung.com/latin/feed", Cats.Oficial, "es");
            A(l, "Samsung Newsroom (global)", "https://news.samsung.com/global/feed", Cats.Oficial, "en");
            A(l, "Samsung Mobile Press", "https://www.samsungmobilepress.com/feed", Cats.Oficial, "en");
            A(l, "Apple Newsroom Latinoamérica", "https://www.apple.com/la/newsroom/rss-feed.rss", Cats.Oficial, "es");
            A(l, "Apple Newsroom", "https://www.apple.com/newsroom/rss-feed.rss", Cats.Oficial, "en");
            A(l, "Apple: actualizaciones de software", "https://developer.apple.com/news/releases/rss/releases.rss", Cats.Oficial, "en");
            A(l, "Huawei", "https://www.huawei.com/en/rss-feeds/huawei-updates/rss", Cats.Oficial, "en");
            A(l, "Google (blog Latinoamérica)", "https://blog.google/intl/es-419/rss/", Cats.Oficial, "es");
            A(l, "Google (blog oficial)", "https://blog.google/rss/", Cats.Oficial, "en");
            A(l, "Android Developers", "https://android-developers.googleblog.com/feeds/posts/default", Cats.Oficial, "en");
            A(l, "Chrome: versiones", "https://chromereleases.googleblog.com/feeds/posts/default", Cats.Oficial, "en");
            A(l, "Windows (blog oficial)", "https://blogs.windows.com/feed/", Cats.Oficial, "en");
            A(l, "Windows Insider", "https://blogs.windows.com/windows-insider/feed/", Cats.Oficial, "en");
            A(l, "Lenovo y Motorola", "https://news.lenovo.com/feed/", Cats.Oficial, "en");
            A(l, "Nokia", "https://www.nokia.com/newsroom/feed/", Cats.Oficial, "en");
            A(l, "NVIDIA (prensa)", "https://nvidianews.nvidia.com/releases.xml", Cats.Oficial, "en");
            A(l, "AMD (prensa)", "https://ir.amd.com/news-events/press-releases/rss", Cats.Oficial, "en");
            A(l, "ASUS (prensa)", "https://press.asus.com/rss.xml", Cats.Oficial, "en");
            A(l, "Meta", "https://about.fb.com/news/feed/", Cats.Oficial, "en");
            A(l, "Ubuntu", "https://ubuntu.com/blog/feed", Cats.Oficial, "en");
            A(l, "Raspberry Pi", "https://www.raspberrypi.com/news/feed/", Cats.Oficial, "en");
            // Espacio (SpaceX, Starlink, NASA) y medios generalistas muy conocidos
            A(l, "NASA", "https://www.nasa.gov/news-release/feed/", Cats.Oficial, "en");
            A(l, "SpaceX y Starlink (Teslarati)", "https://www.teslarati.com/category/news/spacex/feed/", Cats.Gen, "en");
            A(l, "Space.com", "https://www.space.com/feeds/all", Cats.Gen, "en");
            A(l, "SpaceNews", "https://spacenews.com/feed/", Cats.Gen, "en");
            A(l, "Ars Technica (espacio)", "https://arstechnica.com/space/feed/", Cats.Gen, "en");
            A(l, "Electrek", "https://electrek.co/feed/", Cats.Gen, "en");
            A(l, "BBC Mundo Tecnología", "https://feeds.bbci.co.uk/mundo/temas/tecnologia/rss.xml", Cats.Gen, "es");
            A(l, "BBC Technology", "https://feeds.bbci.co.uk/news/technology/rss.xml", Cats.Gen, "en");
            A(l, "The New York Times (Technology)", "https://rss.nytimes.com/services/xml/rss/nyt/Technology.xml", Cats.Gen, "en");
            A(l, "CNBC Technology", "https://www.cnbc.com/id/19854910/device/rss/rss.html", Cats.Gen, "en");
            A(l, "Forbes Innovation", "https://www.forbes.com/innovation/feed/", Cats.Gen, "en");
            A(l, "Mashable (Tech)", "https://mashable.com/feeds/rss/tech", Cats.Gen, "en");
            A(l, "MakeUseOf", "https://www.makeuseof.com/feed/", Cats.Sw, "en");
            return l;
        }

        // Fuentes agregadas por el usuario: una por linea  Nombre | URL | Categoria | es/en
        public static List<Source> LoadExtra()
        {
            var l = new List<Source>();
            try
            {
                if (!File.Exists(Paths.Extra)) return l;
                foreach (string raw in File.ReadAllLines(Paths.Extra, Encoding.UTF8))
                {
                    string line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith("#")) continue;
                    string[] p = line.Split('|');
                    if (p.Length < 2) continue;
                    string url = p[1].Trim();
                    if (!Net.IsHttp(url)) continue;
                    string cat = Cats.Gen;
                    if (p.Length > 2)
                        foreach (string c in Cats.All)
                            if (string.Equals(c, p[2].Trim(), StringComparison.OrdinalIgnoreCase)) cat = c;
                    string lang = (p.Length > 3 && p[3].Trim().ToLowerInvariant() == "en") ? "en" : "es";
                    l.Add(new Source { Name = p[0].Trim(), Url = url, Cat = cat, Lang = lang, Custom = true });
                }
            }
            catch { }
            return l;
        }

        public static void EnsureExtraFile()
        {
            if (File.Exists(Paths.Extra)) return;
            File.WriteAllText(Paths.Extra,
                "# Fuentes propias de Noticias Tech (una por linea). Guarde y reinicie la app.\r\n" +
                "# Formato:  Nombre | direccion del RSS | Categoria | idioma (es / en)\r\n" +
                "# Categorias: IA, Celulares, Hardware PC, Software, Videojuegos, Juegos gratis, Seguridad, General\r\n" +
                "# Ejemplo:\r\n" +
                "# Mi blog favorito | https://ejemplo.com/feed/ | General | es\r\n", new UTF8Encoding(false));
        }
    }

    // ------------------------------------------------------------------ texto
    static class Txt
    {
        static readonly Regex reScript = new Regex(@"<(script|style)\b[^>]*>.*?</\1>", RegexOptions.Singleline | RegexOptions.IgnoreCase | RegexOptions.Compiled);
        static readonly Regex reTags = new Regex(@"<[^>]*>", RegexOptions.Compiled);
        static readonly Regex reWs = new Regex(@"\s+", RegexOptions.Compiled);
        static readonly Regex reTail = new Regex(@"(The post .{0,200} appeared first on .*|La entrada .{0,200} se public. primero en .*|Continue reading.*|Read more\W*$|\[\s*…\s*\]|\[\s*\.\.\.\s*\])$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        public static string Norm(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            string d = s.ToLowerInvariant().Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder(d.Length);
            foreach (char c in d)
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) sb.Append(c);
            return sb.ToString();
        }

        public static string Clean(string html, int max)
        {
            if (string.IsNullOrEmpty(html)) return "";
            string s = html;
            if (s.IndexOf("&lt;", StringComparison.Ordinal) >= 0) s = WebUtility.HtmlDecode(s);
            s = reScript.Replace(s, " ");
            s = reTags.Replace(s, " ");
            s = WebUtility.HtmlDecode(s);
            s = s.Replace(' ', ' ');
            s = reWs.Replace(s, " ").Trim();
            s = reTail.Replace(s, "").Trim();
            if (max > 0 && s.Length > max)
            {
                int cut = s.LastIndexOf(' ', max);
                if (cut < max / 2) cut = max;
                s = s.Substring(0, cut).TrimEnd(' ', ',', ';', ':', '-') + "…";
            }
            return s;
        }

        public static string Ago(DateTime utc)
        {
            TimeSpan t = DateTime.UtcNow - utc;
            if (t.TotalMinutes < 1) return "ahora";
            if (t.TotalMinutes < 60) return "hace " + (int)t.TotalMinutes + " min";
            if (t.TotalHours < 24) return "hace " + (int)t.TotalHours + " h";
            int d = (int)t.TotalDays;
            return d == 1 ? "hace 1 día" : "hace " + d + " días";
        }

        static readonly Dictionary<string, string> zones = new Dictionary<string, string> {
            {"UT","+00:00"},{"UTC","+00:00"},{"GMT","+00:00"},{"Z","+00:00"},
            {"EST","-05:00"},{"EDT","-04:00"},{"CST","-06:00"},{"CDT","-05:00"},
            {"MST","-07:00"},{"MDT","-06:00"},{"PST","-08:00"},{"PDT","-07:00"},
            {"CET","+01:00"},{"CEST","+02:00"},{"BST","+01:00"},{"WET","+00:00"},{"WEST","+01:00"},
            {"COT","-05:00"}
        };
        static readonly Regex reDay = new Regex(@"^[^\d\s,]{2,10}\.?,\s*", RegexOptions.Compiled);
        static readonly Regex reZone = new Regex(@"\s\(?([A-Za-z]{1,5})\)?$", RegexOptions.Compiled);
        static readonly Regex reOff = new Regex(@"([+-]\d{2})(\d{2})$", RegexOptions.Compiled);

        public static bool TryDate(string s, out DateTime utc)
        {
            utc = DateTime.MinValue;
            if (string.IsNullOrWhiteSpace(s)) return false;
            s = reWs.Replace(s.Trim(), " ");
            s = reDay.Replace(s, "");
            Match m = reZone.Match(s);
            if (m.Success)
            {
                string off;
                if (zones.TryGetValue(m.Groups[1].Value.ToUpperInvariant(), out off))
                    s = s.Substring(0, m.Index) + " " + off;
                else if (!Regex.IsMatch(m.Groups[1].Value, "^(am|pm)$", RegexOptions.IgnoreCase))
                    s = s.Substring(0, m.Index);
            }
            s = reOff.Replace(s, "$1:$2");
            DateTimeOffset dto;
            if (DateTimeOffset.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AllowWhiteSpaces, out dto) ||
                DateTimeOffset.TryParse(s, new CultureInfo("es-ES"), DateTimeStyles.AssumeUniversal | DateTimeStyles.AllowWhiteSpaces, out dto))
            {
                utc = dto.UtcDateTime;
                return true;
            }
            return false;
        }

        public static string Key(string link)
        {
            string k = link.Trim();
            int h = k.IndexOf('#'); if (h >= 0) k = k.Substring(0, h);
            int q = k.IndexOf('?');
            if (q >= 0 && k.IndexOf("utm_", q, StringComparison.OrdinalIgnoreCase) >= 0) k = k.Substring(0, q);
            k = k.ToLowerInvariant();
            if (k.StartsWith("https://")) k = k.Substring(8); else if (k.StartsWith("http://")) k = k.Substring(7);
            if (k.StartsWith("www.")) k = k.Substring(4);
            return k.TrimEnd('/');
        }
    }

    // ------------------------------------------------------------------ clasificador por palabras clave
    static class Classifier
    {
        static readonly string[] cats = { Cats.IA, Cats.Cel, Cats.Hw, Cats.Juegos, Cats.Seg, Cats.Sw };
        static readonly Regex[] rx;

        static Regex R(string words)
        {
            return new Regex(@"(?<![a-z0-9])(?:" + words + @")(?![a-z0-9])", RegexOptions.Compiled | RegexOptions.CultureInvariant);
        }

        static Classifier()
        {
            rx = new Regex[] {
                R(@"ia|ai|a\.i\.|inteligencia artificial|artificial intelligence|chatgpt|openai|gpt-?\d[\w.]*|gpt|gemini|claude|anthropic|copilot|llms?|machine learning|deep learning|aprendizaje automatico|deepmind|midjourney|stable diffusion|grok|xai|deepseek|chatbots?|agentes? de ia|ai agents?|agentic|generativa|generative|redes? neuronal(?:es)?|neural networks?|perplexity|hugging face|agi|superinteligencia|superintelligence|modelos? de lenguaje|language models?|notebooklm|sora"),
                R(@"iphone|iphones|android|smartphones?|celular(?:es)?|movil(?:es)?|telefonos?|phones?|galaxy|pixel|xiaomi|redmi|oneplus|oppo|realme|huawei|motorola|nothing phone|snapdragon|mediatek|dimensity|exynos|ios \d+|one ui|hyperos|plegables?|foldables?|tablets?|ipad|smartwatch(?:es)?|apple watch|galaxy watch|5g|esim"),
                R(@"gpus?|cpus?|rtx|gtx|geforce|radeon|ryzen|intel|amd|nvidia|core ultra|tarjetas? graficas?|graphics cards?|procesador(?:es)?|processors?|placas? base|motherboards?|ssd|nvme|ddr[45]|ram|monitor(?:es)?|monitors|portatil(?:es)?|laptops?|pc|pcs|mini pc|fuente de alimentacion|psu|refrigeracion liquida|disipador|chipset|threadripper|epyc|xeon|tsmc|chips?|semiconductor(?:es)?|semiconductors|overclock(?:ing)?|benchmarks?|teclados?|keyboards?|perifericos|arrow lake|panther lake|nova lake|zen \d|am5|lga ?\d+|vram|hdd|disco duro"),
                R(@"videojuegos?|juegos?|games?|gaming|playstation|ps[456]|xbox|nintendo|switch 2|nintendo switch|steam|steam deck|epic games|gta|gta 6|zelda|mario|fortnite|minecraft|call of duty|esports|game pass|dlc|rpg|shooter|trailer|gameplay"),
                R(@"ciberseguridad|cybersecurity|malware|ransomware|phishing|vulnerabilidad(?:es)?|vulnerabilit(?:y|ies)|hackers?|hackeo|hackean|hacked|hacking|brecha|breach(?:es)?|zero-day|0-day|exploits?|cve-\d+-\d+|ciberataques?|cyberattacks?|estafas?|scams?|spyware|botnet|contrasenas?|passwords?|filtracion de datos|troyanos?|trojan|backdoor|patch tuesday|ciberdelincuentes|fraude|ddos"),
                R(@"windows|windows 1[01]|linux|ubuntu|debian|fedora|macos|chrome|firefox|edge|navegador(?:es)?|browsers?|apps?|aplicacion(?:es)?|whatsapp|telegram|instagram|tiktok|youtube|spotify|netflix|office|excel|kernel|open source|codigo abierto|software|drivers?|github|python|rust|javascript|programacion|developers?|desarrolladores|gnome|kde|wine|android studio|visual studio|vs code")
            };
        }

        // Juegos gratis: basta con que el titular lo diga
        static readonly Regex rxGratis = R(@"juegos? (?:de pc |de steam |completos? )?gratis|juegos? gratuitos?|juegazos? gratis|gratis (?:en|para|por) (?:steam|epic|epic games|epic games store|gog|prime gaming|playstation|ps plus|xbox|pc)|(?:steam|epic|epic games|epic games store|gog|prime gaming) (?:regala|regalan|regalara)|regala(?:n)? (?:un |dos |tres |este |estos |\d+ )?juegos?|free (?:[a-z0-9]+ ){0,3}games?|free to keep|free (?:on|at) (?:steam|epic|epic games|the epic games store|gog|prime gaming)|giveaways?|free weekend|fin de semana gratis|gratis para siempre|gratis y para siempre");

        static int Hits(Regex r, string s)
        {
            if (s.Length == 0) return 0;
            int n = r.Matches(s).Count;
            return n > 3 ? 3 : n;
        }

        public static string Classify(string title, string summary, string srcCat)
        {
            string t = Txt.Norm(title), s = Txt.Norm(summary);
            if (srcCat == Cats.Oficial) return Cats.Oficial;   // comunicados del propio fabricante
            if (srcCat == Cats.Gratis || rxGratis.IsMatch(t)) return Cats.Gratis;
            string best = srcCat;
            int bestScore = (srcCat == Cats.Gen) ? 2 : 4;
            for (int i = 0; i < cats.Length; i++)
            {
                int sc = Hits(rx[i], t) * 3 + Hits(rx[i], s);
                if (cats[i] == srcCat) sc += 4;
                if (sc > bestScore) { bestScore = sc; best = cats[i]; }
            }
            return best;
        }
    }

    // ------------------------------------------------------------------ red
    static class Net
    {
        public const string UA = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36 NoticiasTech/1.0";

        public static void Init()
        {
            try { ServicePointManager.SecurityProtocol = (SecurityProtocolType)(3072 | 12288); }
            catch { try { ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; } catch { } }
            ServicePointManager.DefaultConnectionLimit = 24;
            ServicePointManager.Expect100Continue = false;
        }

        public static bool IsHttp(string url)
        {
            Uri u;
            return Uri.TryCreate(url, UriKind.Absolute, out u) && (u.Scheme == Uri.UriSchemeHttp || u.Scheme == Uri.UriSchemeHttps);
        }

        public static byte[] Download(string url, int maxBytes, int timeoutMs, string accept)
        {
            if (!IsHttp(url)) throw new InvalidOperationException("Dirección no válida");
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.UserAgent = UA;
            req.Accept = accept;
            req.Headers["Accept-Language"] = "es-ES,es;q=0.9,en;q=0.8";
            req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            req.Timeout = timeoutMs;
            req.ReadWriteTimeout = timeoutMs;
            req.AllowAutoRedirect = true;
            req.MaximumAutomaticRedirections = 6;
            using (WebResponse resp = req.GetResponse())
            using (Stream st = resp.GetResponseStream())
            using (MemoryStream ms = new MemoryStream())
            {
                byte[] buf = new byte[16384];
                int n;
                while ((n = st.Read(buf, 0, buf.Length)) > 0)
                {
                    ms.Write(buf, 0, n);
                    if (ms.Length > maxBytes) throw new InvalidOperationException("Respuesta demasiado grande");
                }
                return ms.ToArray();
            }
        }

        public static string Explain(Exception ex)
        {
            WebException we = ex as WebException;
            if (we != null)
            {
                HttpWebResponse r = we.Response as HttpWebResponse;
                if (r != null) return "Error HTTP " + (int)r.StatusCode;
                if (we.Status == WebExceptionStatus.Timeout) return "Sin respuesta (tiempo agotado)";
                if (we.Status == WebExceptionStatus.NameResolutionFailure) return "No se encontró el servidor";
                return "Sin conexión (" + we.Status + ")";
            }
            if (ex is XmlException) return "El contenido no es un RSS válido";
            return ex.Message;
        }
    }

    // ------------------------------------------------------------------ actualizacion automatica
    // Lee versiones/windows/ultima-version.txt del repositorio, descarga el .exe nuevo junto al actual,
    // comprueba su SHA-256 y lo cambia cuando la ventana esta oculta o al cerrar (sin interrumpir la lectura).
    static class Updater
    {
        const string Base = "https://raw.githubusercontent.com/brandon2136gcgc/APP-Noticias/main/versiones/windows/";
        static readonly Regex rxFile = new Regex(@"^NoticiasTech-v[0-9.]+\.exe$");
        static readonly Regex rxSha = new Regex(@"^[0-9a-fA-F]{64}$");
        static int busy;

        /// <summary>Version descargada y verificada que espera a instalarse (null si no hay).</summary>
        public static volatile string ReadyVer;

        static string Exe { get { return Application.ExecutablePath; } }
        static string Pending { get { return Exe + ".nuevo"; } }

        /// <summary>La copia de la carpeta del proyecto se compila a mano: no se actualiza sola.</summary>
        public static bool IsDev { get { return File.Exists(Path.Combine(Path.GetDirectoryName(Exe), "NoticiasTech.cs")); } }

        public static void CleanUp() { try { if (File.Exists(Pending)) File.Delete(Pending); } catch { } }

        /// <summary>Si esta copia es la instalada, mantiene al dia la version que muestra "Aplicaciones instaladas".</summary>
        public static void SyncInstalledVersion()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\NoticiasTech", true))
                {
                    if (k == null) return;
                    string loc = k.GetValue("InstallLocation") as string;
                    if (loc == null || !string.Equals(loc.TrimEnd('\\'), Path.GetDirectoryName(Exe).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) return;
                    if ((k.GetValue("DisplayVersion") as string) != Application.ProductVersion) k.SetValue("DisplayVersion", Application.ProductVersion);
                }
            }
            catch { }
        }

        /// <summary>Busca y descarga (bloquea: llamar desde un hilo). Devuelve un texto para mostrar.</summary>
        public static string Check()
        {
            if (IsDev) return "Esta copia es la de la carpeta del proyecto y se compila a mano; las copias instaladas se actualizan solas.";
            if (Interlocked.Exchange(ref busy, 1) == 1) return "Ya se está buscando una actualización.";
            try
            {
                if (ReadyVer != null && File.Exists(Pending)) return "La versión " + ReadyVer + " ya está descargada.";
                string txt = Encoding.UTF8.GetString(Net.Download(Base + "ultima-version.txt", 8192, 15000, "text/plain, */*"));
                Dictionary<string, string> map = new Dictionary<string, string>();
                foreach (string raw in txt.Split('\n'))
                {
                    string line = raw.Trim().TrimStart((char)0xFEFF);
                    int i = line.IndexOf('=');
                    if (i > 0) map[line.Substring(0, i).Trim()] = line.Substring(i + 1).Trim();
                }
                string ver, file, sha;
                Version vNew, vCur;
                if (!map.TryGetValue("version", out ver) || !Version.TryParse(ver, out vNew)) return "No se pudo leer la versión publicada.";
                if (!Version.TryParse(Application.ProductVersion, out vCur)) vCur = new Version(0, 0);
                if (vNew <= vCur) return "Ya tiene la última versión (" + Application.ProductVersion + ").";
                map.TryGetValue("file", out file); map.TryGetValue("sha256", out sha);
                if (file == null || sha == null || !rxFile.IsMatch(file) || !rxSha.IsMatch(sha)) return "Los datos de la versión " + ver + " no son válidos.";
                byte[] data = Net.Download(Base + file, 64 * 1024 * 1024, 60000, "*/*");
                string hash;
                using (System.Security.Cryptography.SHA256 h = System.Security.Cryptography.SHA256.Create())
                    hash = BitConverter.ToString(h.ComputeHash(data)).Replace("-", "");
                if (!string.Equals(hash, sha, StringComparison.OrdinalIgnoreCase))
                    return "La descarga de la versión " + ver + " no coincide con su huella; se reintentará más tarde.";
                File.WriteAllBytes(Pending, data);
                ReadyVer = ver;
                return "Versión " + ver + " descargada.";
            }
            catch (Exception ex) { return "No se pudo buscar la actualización: " + Net.Explain(ex); }
            finally { Interlocked.Exchange(ref busy, 0); }
        }

        /// <summary>Deja programado el cambio del .exe para cuando este proceso termine. El que llama debe cerrar la app.</summary>
        public static bool Apply(bool restart, bool minimized)
        {
            if (ReadyVer == null || !File.Exists(Pending)) return false;
            try
            {
                // El .exe no puede reemplazarse mientras corre: lo hace cmd un instante despues (con un reintento).
                string mv = "move /y \"" + Pending + "\" \"" + Exe + "\" >nul 2>&1";
                string cmd = "/c ping 127.0.0.1 -n 3 >nul & " + mv + " || (ping 127.0.0.1 -n 6 >nul & " + mv + ")";
                if (restart) cmd += " & start \"\" \"" + Exe + "\"" + (minimized ? " /min" : "");
                ProcessStartInfo psi = new ProcessStartInfo("cmd.exe", cmd);
                psi.CreateNoWindow = true; psi.UseShellExecute = false; psi.WorkingDirectory = Path.GetTempPath();
                Process.Start(psi);
                ReadyVer = null;
                return true;
            }
            catch { return false; }
        }
    }

    // ------------------------------------------------------------------ lector RSS / Atom
    static class Feed
    {
        static readonly Regex reImg = new Regex(@"<img[^>]+?src\s*=\s*[""']([^""']+)[""']", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        static readonly Regex reBadAmp = new Regex(@"&(?!(?:amp|lt|gt|quot|apos|#\d{1,7}|#x[0-9a-fA-F]{1,6});)", RegexOptions.Compiled);
        static readonly Regex reCtl = new Regex(@"[\x00-\x08\x0B\x0C\x0E-\x1F]", RegexOptions.Compiled);
        static readonly Regex reEnc = new Regex(@"^\s*<\?xml[^>]*encoding\s*=\s*[""']([^""']+)[""']", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        static XmlDocument LoadXml(byte[] data)
        {
            XmlReaderSettings st = new XmlReaderSettings();
            st.DtdProcessing = DtdProcessing.Ignore;
            st.XmlResolver = null;
            st.CheckCharacters = false;
            try
            {
                XmlDocument doc = new XmlDocument();
                doc.XmlResolver = null;
                using (MemoryStream ms = new MemoryStream(data))
                using (XmlReader r = XmlReader.Create(ms, st))
                    doc.Load(r);
                return doc;
            }
            catch (XmlException)
            {
                // Segundo intento: reparar entidades HTML sueltas y caracteres de control
                string head = Encoding.ASCII.GetString(data, 0, Math.Min(data.Length, 200));
                Encoding enc = Encoding.UTF8;
                Match m = reEnc.Match(head);
                if (m.Success) { try { enc = Encoding.GetEncoding(m.Groups[1].Value); } catch { } }
                string s = enc.GetString(data);
                int lt = s.IndexOf('<');
                if (lt > 0) s = s.Substring(lt);
                s = reCtl.Replace(s, "");
                s = reBadAmp.Replace(s, "&amp;");
                XmlDocument doc = new XmlDocument();
                doc.XmlResolver = null;
                using (StringReader sr = new StringReader(s))
                using (XmlReader r = XmlReader.Create(sr, st))
                    doc.Load(r);
                return doc;
            }
        }

        const int MaxPerFeed = 60;

        static bool LooksImage(string url)
        {
            string u = url.ToLowerInvariant();
            int q = u.IndexOf('?'); if (q >= 0) u = u.Substring(0, q);
            return u.EndsWith(".jpg") || u.EndsWith(".jpeg") || u.EndsWith(".png") || u.EndsWith(".webp");
        }

        static string MediaUrl(XmlElement c)
        {
            string url = c.GetAttribute("url");
            if (url.Length == 0) return null;
            if (c.LocalName == "thumbnail") return url;
            string medium = c.GetAttribute("medium"), type = c.GetAttribute("type");
            if (medium == "image" || type.StartsWith("image/", StringComparison.OrdinalIgnoreCase)) return url;
            if (medium.Length == 0 && type.Length == 0 && LooksImage(url)) return url;
            return null;
        }

        public static List<Article> Parse(byte[] data, Source src)
        {
            XmlDocument doc = LoadXml(data);
            List<Article> res = new List<Article>();
            DateTime now = DateTime.UtcNow;
            Uri baseUri = new Uri(src.Url);
            foreach (XmlNode n in doc.GetElementsByTagName("*"))
            {
                XmlElement it = n as XmlElement;
                if (it == null) continue;
                if (it.LocalName != "item" && it.LocalName != "entry") continue;

                string title = null, link = null, guid = null, desc = null, content = null, date = null, upd = null, img = null;
                foreach (XmlNode cn in it.ChildNodes)
                {
                    XmlElement c = cn as XmlElement;
                    if (c == null) continue;
                    bool media = c.Prefix == "media" || c.NamespaceURI.IndexOf("mrss", StringComparison.OrdinalIgnoreCase) >= 0;
                    switch (c.LocalName)
                    {
                        case "title":
                            if (!media && title == null) title = c.InnerText;
                            break;
                        case "link":
                            {
                                string href = c.GetAttribute("href");
                                if (href.Length > 0)
                                {
                                    string rel = c.GetAttribute("rel");
                                    if ((rel.Length == 0 || rel == "alternate") && link == null) link = href;
                                    else if (rel == "enclosure" && img == null && c.GetAttribute("type").StartsWith("image", StringComparison.OrdinalIgnoreCase)) img = href;
                                }
                                else if (link == null && c.InnerText.Trim().Length > 0) link = c.InnerText.Trim();
                            }
                            break;
                        case "guid":
                        case "id":
                            guid = c.InnerText.Trim();
                            break;
                        case "description":
                        case "summary":
                            if (!media && desc == null) desc = c.InnerText;
                            break;
                        case "encoded":
                            content = c.InnerText;
                            break;
                        case "content":
                            if (media) { if (img == null) img = MediaUrl(c); }
                            else if (content == null) content = c.GetAttribute("type") == "xhtml" ? c.InnerXml : c.InnerText;
                            break;
                        case "thumbnail":
                            { string u = MediaUrl(c); if (u != null) img = u; }
                            break;
                        case "enclosure":
                            if (img == null && c.GetAttribute("type").StartsWith("image", StringComparison.OrdinalIgnoreCase) && c.GetAttribute("url").Length > 0)
                                img = c.GetAttribute("url");
                            break;
                        case "group":
                            foreach (XmlNode gn in c.ChildNodes)
                            {
                                XmlElement g = gn as XmlElement;
                                if (g == null || img != null) continue;
                                if (g.LocalName == "thumbnail" || g.LocalName == "content") img = MediaUrl(g);
                            }
                            break;
                        case "pubDate":
                        case "published":
                        case "date":
                        case "issued":
                            if (date == null) date = c.InnerText;
                            break;
                        case "updated":
                        case "modified":
                            if (upd == null) upd = c.InnerText;
                            break;
                    }
                }

                if (link == null && guid != null && Net.IsHttp(guid)) link = guid;
                if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(link)) continue;
                Uri abs;
                if (!Uri.TryCreate(baseUri, link.Trim(), out abs)) continue;
                if (abs.Scheme != Uri.UriSchemeHttp && abs.Scheme != Uri.UriSchemeHttps) continue;

                if (img == null)
                {
                    Match m = reImg.Match((content ?? "") + " " + (desc ?? ""));
                    if (m.Success) img = m.Groups[1].Value;
                }
                if (img != null)
                {
                    img = WebUtility.HtmlDecode(img.Trim());
                    Uri iu;
                    if (Uri.TryCreate(baseUri, img, out iu) && (iu.Scheme == Uri.UriSchemeHttp || iu.Scheme == Uri.UriSchemeHttps)
                        && !iu.AbsolutePath.EndsWith(".gif", StringComparison.OrdinalIgnoreCase)
                        && !iu.AbsolutePath.EndsWith(".svg", StringComparison.OrdinalIgnoreCase))
                        img = iu.AbsoluteUri;
                    else img = null;
                }

                DateTime d;
                bool hasDate = Txt.TryDate(date, out d) || Txt.TryDate(upd, out d);
                if (!hasDate) d = now;
                if (d > now.AddMinutes(5)) d = now;
                if (d < now.AddDays(-Store.KeepDays)) continue;

                Article a = new Article();
                a.T = Txt.Clean(title, 220);
                if (a.T.Length == 0) continue;
                a.L = abs.AbsoluteUri;
                a.K = Txt.Key(a.L);
                string sum = Txt.Clean(desc ?? content, 300);
                if (sum.StartsWith("Article URL:", StringComparison.OrdinalIgnoreCase)) sum = "";
                if (sum.Length < 20 && content != null && desc != null) sum = Txt.Clean(content, 300);
                a.S = sum;
                a.Src = src.Name;
                a.Lg = src.Lang;
                a.I = img;
                a.D = d.Ticks;
                a.F = now.Ticks;
                a.C = Classifier.Classify(a.T, a.S, src.Cat);
                res.Add(a);
            }
            // Algunas fuentes entregan cientos de entradas: quedarse con las mas recientes
            if (res.Count > MaxPerFeed) res = res.OrderByDescending(x => x.D).Take(MaxPerFeed).ToList();
            return res;
        }

        public static List<Article> Fetch(Source src)
        {
            byte[] data = Net.Download(src.Url, 8 * 1024 * 1024, 20000,
                "application/rss+xml, application/atom+xml, application/xml;q=0.9, text/xml;q=0.8, */*;q=0.5");
            return src.Kind == "epic" ? Epic.Parse(data, src) : Parse(data, src);
        }

        // Consulta todas las fuentes en paralelo. onDone se llama desde hilos de trabajo.
        public static void FetchAll(List<Source> srcs, Action<Source, List<Article>> onDone)
        {
            Queue<Source> q = new Queue<Source>(srcs);
            int nThreads = Math.Min(12, Math.Max(1, srcs.Count));
            Thread[] ths = new Thread[nThreads];
            for (int i = 0; i < nThreads; i++)
            {
                ths[i] = new Thread(delegate()
                {
                    while (true)
                    {
                        Source s;
                        lock (q) { if (q.Count == 0) return; s = q.Dequeue(); }
                        List<Article> items = null;
                        try
                        {
                            items = Fetch(s);
                            s.Count = items.Count;
                            s.Status = items.Count > 0 ? "Correcto" : "Sin noticias recientes";
                        }
                        catch (Exception ex)
                        {
                            s.Count = -1;
                            s.Status = Net.Explain(ex);
                        }
                        try { onDone(s, items); } catch { }
                    }
                });
                ths[i].IsBackground = true;
                ths[i].Start();
            }
            foreach (Thread t in ths) t.Join();
        }
    }

    // ------------------------------------------------------------------ juegos gratis de Epic Games
    // Epic no tiene RSS: se lee el listado JSON publico que usa su propia tienda.
    static class Epic
    {
        static object G(object o, params string[] path)
        {
            foreach (string k in path)
            {
                Dictionary<string, object> d = o as Dictionary<string, object>;
                if (d == null || !d.TryGetValue(k, out o)) return null;
            }
            return o;
        }
        static object[] Arr(object o) { object[] a = o as object[]; return a ?? new object[0]; }
        static string Str(object o) { return o as string; }

        static Dictionary<string, object> FreeOffer(object promos, string field)
        {
            foreach (object grp in Arr(G(promos, field)))
                foreach (object of in Arr(G(grp, "promotionalOffers")))
                {
                    object pct = G(of, "discountSetting", "discountPercentage");
                    try { if (pct != null && Convert.ToInt32(pct) == 0) return of as Dictionary<string, object>; } catch { }
                }
            return null;
        }

        static bool Date(object o, out DateTime utc)
        {
            utc = DateTime.MinValue;
            string s = o as string;
            return s != null && DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out utc);
        }

        static string Day(DateTime utc)
        {
            return utc.ToLocalTime().ToString("d 'de' MMMM", new CultureInfo("es-ES"));
        }

        public static List<Article> Parse(byte[] data, Source src)
        {
            JavaScriptSerializer js = new JavaScriptSerializer();
            js.MaxJsonLength = int.MaxValue;
            object root = js.DeserializeObject(Encoding.UTF8.GetString(data));
            object[] els = G(root, "data", "Catalog", "searchStore", "elements") as object[];
            if (els == null) throw new XmlException("Respuesta inesperada de Epic Games");
            List<Article> res = new List<Article>();
            DateTime now = DateTime.UtcNow;
            foreach (object el in els)
            {
                string title = Str(G(el, "title"));
                object promos = G(el, "promotions");
                if (string.IsNullOrWhiteSpace(title) || promos == null) continue;
                Dictionary<string, object> cur = FreeOffer(promos, "promotionalOffers");
                Dictionary<string, object> next = cur == null ? FreeOffer(promos, "upcomingPromotionalOffers") : null;
                Dictionary<string, object> of = cur ?? next;
                if (of == null) continue;
                DateTime start, end;
                if (!Date(G(of, "startDate"), out start) || !Date(G(of, "endDate"), out end) || end < now) continue;

                string slug = null;
                foreach (object m in Arr(G(el, "catalogNs", "mappings"))) if (slug == null) slug = Str(G(m, "pageSlug"));
                foreach (object m in Arr(G(el, "offerMappings"))) if (slug == null) slug = Str(G(m, "pageSlug"));
                if (slug == null) slug = Str(G(el, "productSlug"));
                if (slug == null) slug = Str(G(el, "urlSlug"));
                if (slug != null && slug.EndsWith("/home")) slug = slug.Substring(0, slug.Length - 5);
                string link = slug != null && Regex.IsMatch(slug, @"^[A-Za-z0-9][A-Za-z0-9\-_/]*$")
                    ? "https://store.epicgames.com/es-ES/p/" + slug : "https://store.epicgames.com/es-ES/free-games";

                string img = null;
                foreach (string want in new string[] { "OfferImageWide", "DieselStoreFrontWide", "featuredMedia", "Thumbnail", "OfferImageTall" })
                {
                    foreach (object ki in Arr(G(el, "keyImages")))
                        if (img == null && Str(G(ki, "type")) == want && Net.IsHttp(Str(G(ki, "url")) ?? "")) img = Str(G(ki, "url"));
                    if (img != null) break;
                }

                string desc = Txt.Clean(Str(G(el, "description")) ?? "", 220);
                if (desc == title) desc = "";
                Article a = new Article();
                a.Src = src.Name; a.Lg = "es"; a.C = Cats.Gratis; a.I = img; a.L = link; a.F = now.Ticks;
                if (cur != null)
                {
                    a.T = "Gratis ahora en Epic Games: " + title + " (hasta el " + Day(end) + ")";
                    a.S = "Se puede reclamar gratis y queda para siempre en la cuenta. Disponible del " + Day(start) + " al " + Day(end) +
                        " a las " + end.ToLocalTime().ToString("HH:mm") + ". " + desc;
                    DateTime d = start < now.AddDays(-(Store.KeepDays - 1)) ? now.AddDays(-1) : start;
                    a.D = d.Ticks;
                    a.K = Txt.Key(link) + "|gratis|" + start.ToString("yyyyMMdd");
                }
                else
                {
                    a.T = "Próximamente gratis en Epic Games: " + title + " (desde el " + Day(start) + ")";
                    a.S = "Será gratis del " + Day(start) + " al " + Day(end) + ". " + desc;
                    a.D = now.Ticks;
                    a.K = Txt.Key(link) + "|proximo|" + start.ToString("yyyyMMdd");
                }
                a.S = a.S.Trim();
                res.Add(a);
            }
            return res;
        }
    }

    // ------------------------------------------------------------------ traductor oficial de Azure (clave propia)
    // Opcional. Con una clave del recurso "Translator" de Azure la app deja de depender del servicio gratuito de
    // Google, que corta por red. La clave la pega el usuario en la app y se guarda cifrada para su cuenta de Windows.
    static class Az
    {
        public const int MonthMax = 2000000;   // caracteres gratis al mes del plan F0
        public static string Key = "", Region = "";
        public static bool Bad;                // Azure rechazo la clave en esta sesion
        public static long PausedUntil;        // ticks UTC

        public static bool Ready { get { return Key.Length > 0 && !Bad && DateTime.UtcNow.Ticks >= PausedUntil; } }

        public static string Protect(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return Convert.ToBase64String(System.Security.Cryptography.ProtectedData.Protect(Encoding.UTF8.GetBytes(s), null, System.Security.Cryptography.DataProtectionScope.CurrentUser));
        }

        public static string Unprotect(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            try { return Encoding.UTF8.GetString(System.Security.Cryptography.ProtectedData.Unprotect(Convert.FromBase64String(s), null, System.Security.Cryptography.DataProtectionScope.CurrentUser)); }
            catch { return ""; }
        }

        // Contador propio de caracteres del mes, para no pasar del plan gratuito
        static string month; static int used;
        static string UseFile { get { return Path.Combine(Paths.Dir, "traductor-azure.txt"); } }

        public static int Used()
        {
            string now = DateTime.Now.ToString("yyyy-MM");
            if (month != now)
            {
                month = now; used = 0;
                try
                {
                    string[] p = File.ReadAllText(UseFile).Trim().Split(' ');
                    if (p.Length == 2 && p[0] == now) int.TryParse(p[1], out used);
                }
                catch { }
            }
            return used;
        }

        static void Add(int n)
        {
            Used(); used += n;
            try { File.WriteAllText(UseFile, month + " " + used); } catch { }
        }

        public static bool TitleOk { get { return Used() < MonthMax - 50000; } }

        // Los resumenes gastan casi todo: se reparten por dias para que el cupo dure el mes entero
        public static bool SummaryOk
        {
            get { DateTime d = DateTime.Now; return Used() < 1800000L * d.Day / DateTime.DaysInMonth(d.Year, d.Month); }
        }

        public static string[] Call(List<string> lines) { return Call(lines, Key, Region); }

        public static string[] Call(List<string> lines, string key, string region)
        {
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create("https://api.cognitive.microsofttranslator.com/translate?api-version=3.0&from=en&to=es");
            req.Method = "POST";
            req.ContentType = "application/json; charset=UTF-8";
            req.Headers["Ocp-Apim-Subscription-Key"] = key;
            region = (region ?? "").Trim();
            if (region.Length > 0 && !region.Equals("global", StringComparison.OrdinalIgnoreCase)) req.Headers["Ocp-Apim-Subscription-Region"] = region;
            req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            req.Timeout = 20000; req.ReadWriteTimeout = 20000;
            JavaScriptSerializer js = new JavaScriptSerializer();
            js.MaxJsonLength = int.MaxValue;
            List<Dictionary<string, string>> items = new List<Dictionary<string, string>>();
            int chars = 0;
            foreach (string l in lines)
            {
                Dictionary<string, string> d = new Dictionary<string, string>();
                d["Text"] = l; items.Add(d); chars += l.Length;
            }
            byte[] body = Encoding.UTF8.GetBytes(js.Serialize(items));
            req.ContentLength = body.Length;
            using (Stream rs = req.GetRequestStream()) rs.Write(body, 0, body.Length);
            string json;
            using (WebResponse resp = req.GetResponse())
            using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                json = sr.ReadToEnd();
            Add(chars);
            object[] root = js.DeserializeObject(json) as object[];
            if (root == null || root.Length != lines.Count) throw new InvalidOperationException("Respuesta inesperada de Azure");
            string[] res = new string[root.Length];
            for (int i = 0; i < root.Length; i++)
            {
                Dictionary<string, object> o = root[i] as Dictionary<string, object>;
                object[] tr = o != null && o.ContainsKey("translations") ? o["translations"] as object[] : null;
                Dictionary<string, object> t = tr != null && tr.Length > 0 ? tr[0] as Dictionary<string, object> : null;
                res[i] = t != null && t.ContainsKey("text") ? t["text"] as string : null;
            }
            return res;
        }

        /// <summary>Explica en palabras un rechazo de Azure.</summary>
        public static string Explain(int code)
        {
            if (code == 401) return "Azure no reconoce la clave o la región; revísalas en el menú, Traductor de Azure";
            if (code == 403) return "Azure rechazó la petición: cupo gratuito del mes agotado o clave sin permiso";
            if (code == 429) return "Azure pide ir más despacio; se reintenta en unos minutos";
            return null;
        }
    }

    // ------------------------------------------------------------------ traduccion ingles -> espanol
    // Usa el servicio web gratuito del traductor de Google (no oficial, sin clave). Si falla o limita
    // las peticiones, la noticia se queda en ingles y se reintenta en la siguiente actualizacion.
    static class Tr
    {
        public static bool On = true;
        public static string LastError;
        static int running;

        public static string T(Article a) { return On && !string.IsNullOrEmpty(a.TE) ? a.TE : a.T; }
        public static string S(Article a) { return On && !string.IsNullOrEmpty(a.TE) && a.SE != null ? a.SE : a.S; }

        static string[] Call(List<string> lines)
        {
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create("https://translate.googleapis.com/translate_a/single?client=gtx&sl=en&tl=es&dt=t");
            req.Method = "POST";
            req.UserAgent = Net.UA;
            req.ContentType = "application/x-www-form-urlencoded;charset=UTF-8";
            req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            req.Timeout = 20000; req.ReadWriteTimeout = 20000;
            byte[] body = Encoding.UTF8.GetBytes("q=" + Uri.EscapeDataString(string.Join("\n", lines)));
            req.ContentLength = body.Length;
            using (Stream rs = req.GetRequestStream()) rs.Write(body, 0, body.Length);
            string json;
            using (WebResponse resp = req.GetResponse())
            using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                json = sr.ReadToEnd();
            JavaScriptSerializer js = new JavaScriptSerializer();
            js.MaxJsonLength = int.MaxValue;
            object[] root = js.DeserializeObject(json) as object[];
            object[] segs = root != null && root.Length > 0 ? root[0] as object[] : null;
            if (segs == null) throw new InvalidOperationException("Respuesta inesperada del traductor");
            StringBuilder sb = new StringBuilder();
            foreach (object o in segs)
            {
                object[] seg = o as object[];
                if (seg != null && seg.Length > 0 && seg[0] is string) sb.Append((string)seg[0]);
            }
            return sb.ToString().Split('\n');
        }

        static string One(string s)
        {
            List<string> l = new List<string>(); l.Add(s);
            return string.Join(" ", Call(l)).Trim();
        }

        static void SetTitle(Article a, string t)
        {
            t = (t ?? "").Trim();
            a.TE = t.Length > 0 ? t : a.T;
            if (string.IsNullOrEmpty(a.S)) a.SE = "";
            a.N = null;
        }

        static void SetSummary(Article a, string s)
        {
            s = (s ?? "").Trim();
            a.SE = s.Length > 0 ? s : a.S;
            a.N = null;
        }

        public static bool TitlePending(Article a) { return a.Lg == "en" && string.IsNullOrEmpty(a.TE); }
        public static bool SummaryPending(Article a) { return a.Lg == "en" && !string.IsNullOrEmpty(a.TE) && a.SE == null && !string.IsNullOrEmpty(a.S); }

        /// <summary>Lo que queda por traducir, en palabras ("12 títulos y 340 resúmenes"); "" si no queda nada.</summary>
        public static string Left(Store store)
        {
            int t = 0, s = 0;
            foreach (Article a in store.Snapshot())
            {
                if (a.Lg != "en") continue;
                if (string.IsNullOrEmpty(a.TE)) t++;
                if (a.SE == null && !string.IsNullOrEmpty(a.S)) s++;
            }
            if (t == 0 && s == 0) return "";
            if (s == 0) return t + (t == 1 ? " título" : " títulos");
            if (t == 0) return s + (s == 1 ? " resumen" : " resúmenes");
            return t + (t == 1 ? " título y " : " títulos y ") + s + (s == 1 ? " resumen" : " resúmenes");
        }

        // Google limita por red a quien le pide demasiado: cuando responde con un bloqueo
        // se le deja en paz 5, 10, 20, 40 min y como mucho 1 h entre intentos (el boton Traducir reintenta ya).
        public static long BlockedUntil;   // ticks UTC; 0 = libre
        public static int WaitMin;
        public static long LastBlockAt;    // ticks UTC del ultimo rechazo de Google

        public static bool Blocked { get { return DateTime.UtcNow.Ticks < BlockedUntil; } }

        static string BlockMsg()
        {
            return "Google limitó el traductor en esta red; se reintenta a las " + new DateTime(BlockedUntil, DateTimeKind.Utc).ToLocalTime().ToString("HH:mm");
        }

        /// <summary>Motivo por el que quedan noticias sin traducir, si se conoce.</summary>
        public static string Note { get { return Az.Ready && LastError != null ? LastError : (Blocked ? BlockMsg() : LastError); } }

        /// <summary>Sin traductor disponible ahora: Google en pausa y sin clave de Azure utilizable.</summary>
        public static bool Stopped { get { return Blocked && !Az.Ready; } }

        static bool IsBlock(Exception ex)
        {
            WebException we = ex as WebException;
            HttpWebResponse r = we == null ? null : we.Response as HttpWebResponse;
            if (r == null) return false;
            int code = (int)r.StatusCode;
            return code == 429 || code == 403 || code == 503 || (code >= 300 && code < 400);
        }

        // Traduce en segundo plano lo pendiente, primero lo mas reciente.
        public static void Start(Store store, Action progress, Action done)
        {
            if (!On || Stopped) return;
            if (Interlocked.Exchange(ref running, 1) == 1) return;
            Thread t = new Thread(delegate()
            {
                try { Run(store, progress); }
                catch (Exception ex) { LastError = Net.Explain(ex); }
                finally { running = 0; try { done(); } catch { } }
            });
            t.IsBackground = true;
            t.Start();
        }

        // Cupo propio. Medido en traductor.log (2026-12-27): Google acepto 110 peticiones seguidas (330.000 caracteres)
        // y despues rechazo todo con HTTP 429 durante mas de 10 minutos, tambien las noticias recien llegadas.
        // Para no llegar a ese corte la app se limita sola: como mucho HourMax peticiones por hora, y lo antiguo
        // (mas de 24 h) solo puede gastar HourOld, de modo que siempre queda cupo para lo que acaba de llegar.
        const int HourMax = 50, HourOld = 30;
        static List<long> spent;

        static string QuotaFile { get { return Path.Combine(Paths.Dir, "traductor-cupo.txt"); } }

        static int Used()
        {
            if (spent == null)
            {
                spent = new List<long>();
                try
                {
                    if (File.Exists(QuotaFile))
                        foreach (string l in File.ReadAllLines(QuotaFile)) { long t; if (long.TryParse(l.Trim(), out t)) spent.Add(t); }
                }
                catch { }
            }
            long min = DateTime.UtcNow.AddHours(-1).Ticks, now = DateTime.UtcNow.Ticks;
            spent.RemoveAll(t => t < min || t > now);
            spent.Sort();
            return spent.Count;
        }

        static void Spend()
        {
            Used();
            spent.Add(DateTime.UtcNow.Ticks);
            try { File.WriteAllLines(QuotaFile, spent.Select(t => t.ToString()).ToArray()); } catch { }
        }

        /// <summary>Hora local a la que vuelve a haber cupo para ese limite.</summary>
        static string NextSlot(int limit)
        {
            int n = Used();
            if (n < limit || n == 0) return DateTime.Now.ToString("HH:mm");
            return new DateTime(spent[n - limit], DateTimeKind.Utc).AddHours(1).AddMinutes(1).ToLocalTime().ToString("HH:mm");
        }

        class Job { public Article A; public bool Sum; public bool Fresh; }

        /// <summary>Una pasada completa en el hilo que llama (solo para el diagnostico).</summary>
        public static void RunNow(Store store, Action progress) { Run(store, progress); }

        // Orden: lo que el usuario tiene a la vista primero. De las noticias de las ultimas 24 h se traduce
        // titulo y resumen juntos; despues los titulos antiguos y al final los resumenes antiguos.
        // (Antes iban todos los titulos y luego los resumenes: si Google cortaba, los resumenes no llegaban nunca.)
        static void Run(Store store, Action progress)
        {
            LastError = null;
            List<Article> all = store.Snapshot().Where(a => a.Lg == "en").OrderByDescending(a => a.D).ToList();
            long recent = DateTime.UtcNow.AddHours(-24).Ticks;
            List<Job> jobs = new List<Job>();
            foreach (Article a in all.Where(x => x.D >= recent))
            {
                if (string.IsNullOrEmpty(a.TE)) jobs.Add(new Job { A = a, Fresh = true });
                if (a.SE == null && !string.IsNullOrEmpty(a.S)) jobs.Add(new Job { A = a, Sum = true, Fresh = true });
            }
            foreach (Article a in all.Where(x => x.D < recent))
                if (string.IsNullOrEmpty(a.TE)) jobs.Add(new Job { A = a });
            foreach (Article a in all.Where(x => x.D < recent))
                if (a.SE == null && !string.IsNullOrEmpty(a.S)) jobs.Add(new Job { A = a, Sum = true });

            int reqs = 0, chars = 0, done = 0;
            string end = "completo";
            string motor = "google";
            try
            {
                if (Az.Ready)
                {
                    motor = "azure";
                    end = Batches(jobs, progress, true, ref reqs, ref chars, ref done);
                    if (reqs > 0) Log(string.Format("motor=azure pendientes={0} traducidas={1} peticiones={2} caracteres={3} mes={4} fin={5}", jobs.Count, done, reqs, chars, Az.Used(), end));
                    jobs = jobs.Where(j => j.Sum ? j.A.SE == null : string.IsNullOrEmpty(j.A.TE)).ToList();
                    if (jobs.Count == 0 || Blocked) return;
                    // lo que Azure no hizo (cupo del dia o fallo) lo intenta Google con su cupo por hora
                    motor = "google"; reqs = 0; chars = 0; done = 0;
                    string azNote = LastError;
                    end = Batches(jobs, progress, false, ref reqs, ref chars, ref done);
                    if (azNote != null && Az.Ready) LastError = azNote;
                }
                else end = Batches(jobs, progress, false, ref reqs, ref chars, ref done);
            }
            catch (Exception ex) { end = "error: " + Net.Explain(ex); LastError = Net.Explain(ex); }
            if (reqs > 0) Log(string.Format("motor={0} pendientes={1} traducidas={2} peticiones={3} caracteres={4} fin={5}", motor, jobs.Count, done, reqs, chars, end));
        }

        // Registro para poder diagnosticar los cortes de Google con datos (cuantas peticiones aguanta y con que codigo corta)
        static void Log(string line)
        {
            try
            {
                string f = Path.Combine(Paths.Dir, "traductor.log");
                if (File.Exists(f) && new FileInfo(f).Length > 64 * 1024) File.Delete(f);
                File.AppendAllText(f, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + line + "\r\n", new UTF8Encoding(false));
            }
            catch { }
        }

        static int HttpCode(Exception ex)
        {
            WebException we = ex as WebException;
            HttpWebResponse r = we == null ? null : we.Response as HttpWebResponse;
            return r == null ? 0 : (int)r.StatusCode;
        }

        /// <summary>Traduce por lotes, una linea por texto. Devuelve como termino: "completo", "bloqueo HTTP n", "error: ..." o "apagado".</summary>
        static string Batches(List<Job> pend, Action progress, bool az, ref int reqs, ref int total, ref int done)
        {
            // Azure admite lotes mayores y no hace falta espaciarlos tanto
            int MaxItems = az ? 50 : 30, MaxChars = az ? 9000 : 3600, PauseMs = az ? 400 : 2500;
            bool skipped = false;
            int i = 0, fails = 0, cap = MaxItems;
            while (i < pend.Count)
            {
                if (!On) return "apagado";
                List<Job> batch = new List<Job>();
                List<string> lines = new List<string>();
                int chars = 0, start = i;
                while (i < pend.Count && batch.Count < cap)
                {
                    Job j = pend[i];
                    // otro lote (o una pasada anterior) pudo dejarlo ya hecho
                    if (j.Sum ? j.A.SE != null : !string.IsNullOrEmpty(j.A.TE)) { i++; continue; }
                    if (az && !(j.Sum ? Az.SummaryOk : Az.TitleOk)) { skipped = true; i++; continue; }
                    string line = (j.Sum ? j.A.S : j.A.T).Replace('\n', ' ').Replace('\r', ' ');
                    if (batch.Count > 0 && chars + line.Length + 1 > MaxChars) break;
                    batch.Add(j); lines.Add(line);
                    chars += line.Length + 1; i++;
                }
                if (batch.Count == 0) continue;
                int limit = batch[0].Fresh ? HourMax : HourOld;
                if (!az && Used() >= limit)
                {
                    LastError = "se traduce por tandas para no superar el límite de Google; sigue a las " + NextSlot(limit);
                    return "cupo propio (" + Used() + " peticiones en la ultima hora)";
                }
                try
                {
                    reqs++; total += chars;
                    if (!az) Spend();
                    string[] res = az ? Az.Call(lines) : Call(lines);
                    if (res.Length != lines.Count && lines.Count > 1)
                    {
                        // el servicio unio o partio lineas: se repite con la mitad (antes iba una a una y gastaba 30 peticiones)
                        cap = Math.Max(1, lines.Count / 2);
                        i = start;
                        Thread.Sleep(PauseMs);
                        continue;
                    }
                    if (res.Length != lines.Count) res = new string[] { string.Join(" ", res) };
                    for (int k = 0; k < batch.Count; k++)
                    {
                        if (batch[k].Sum) SetSummary(batch[k].A, res[k]); else SetTitle(batch[k].A, res[k]);
                        done++;
                    }
                    cap = MaxItems;
                    fails = 0;
                    if (!az) { WaitMin = 0; BlockedUntil = 0; }
                }
                catch (Exception ex)
                {
                    int code = HttpCode(ex);
                    if (az && (code == 401 || code == 403 || code == 429))
                    {
                        // 401: clave mala (no se insiste en esta sesion); 403: cupo del mes; 429: demasiado deprisa
                        if (code == 401) Az.Bad = true;
                        else Az.PausedUntil = DateTime.UtcNow.AddMinutes(code == 403 ? 360 : 15).Ticks;
                        LastError = Az.Explain(code);
                        return "azure HTTP " + code;
                    }
                    if (!az && IsBlock(ex))
                    {
                        WaitMin = Math.Min(Math.Max(WaitMin * 2, 5), 60);
                        BlockedUntil = DateTime.UtcNow.AddMinutes(WaitMin).Ticks;
                        LastBlockAt = DateTime.UtcNow.Ticks;
                        LastError = BlockMsg();
                        return "bloqueo HTTP " + HttpCode(ex) + " (espera " + WaitMin + " min)";
                    }
                    LastError = Net.Explain(ex);
                    fails++;
                    if (fails >= 3) return "error: " + LastError;
                    Thread.Sleep(4000 * fails);
                    i = start;
                    continue;
                }
                try { progress(); } catch { }
                Thread.Sleep(PauseMs);
            }
            if (skipped)
            {
                LastError = "cupo gratuito de Azure repartido por días; los resúmenes que faltan siguen mañana";
                return "cupo diario de azure";
            }
            return "completo";
        }
    }

    // ------------------------------------------------------------------ almacen local
    class Store
    {
        public const int KeepDays = 5;
        const int MaxItems = 5000;
        readonly object lk = new object();
        readonly Dictionary<string, Article> map = new Dictionary<string, Article>();

        public int Count { get { lock (lk) return map.Count; } }

        public int Merge(List<Article> items, List<Article> added)
        {
            int n = 0;
            lock (lk)
            {
                foreach (Article a in items)
                {
                    Article old;
                    if (map.TryGetValue(a.K, out old))
                    {
                        if (string.IsNullOrEmpty(old.I) && !string.IsNullOrEmpty(a.I)) old.I = a.I;
                        if (a.C == Cats.Gratis) old.C = Cats.Gratis;
                        if (string.IsNullOrEmpty(old.S) && !string.IsNullOrEmpty(a.S)) { old.S = a.S; old.N = null; }
                        continue;
                    }
                    map[a.K] = a;
                    n++;
                    if (added != null) added.Add(a);
                }
            }
            return n;
        }

        public List<Article> Snapshot()
        {
            lock (lk) return new List<Article>(map.Values);
        }

        public void Prune()
        {
            lock (lk)
            {
                long min = DateTime.UtcNow.AddDays(-KeepDays).Ticks;
                List<string> del = new List<string>();
                foreach (KeyValuePair<string, Article> kv in map) if (kv.Value.D < min) del.Add(kv.Key);
                foreach (string k in del) map.Remove(k);
                if (map.Count > MaxItems)
                {
                    foreach (Article a in map.Values.OrderByDescending(x => x.D).Skip(MaxItems).ToList()) map.Remove(a.K);
                }
            }
        }

        static JavaScriptSerializer Json()
        {
            JavaScriptSerializer js = new JavaScriptSerializer();
            js.MaxJsonLength = int.MaxValue;
            return js;
        }

        public void Load()
        {
            try
            {
                if (!File.Exists(Paths.Articles)) return;
                List<Article> l = Json().Deserialize<List<Article>>(File.ReadAllText(Paths.Articles, Encoding.UTF8));
                if (l == null) return;
                lock (lk)
                    foreach (Article a in l)
                        if (a != null && !string.IsNullOrEmpty(a.K) && !string.IsNullOrEmpty(a.T) && a.L != null && Net.IsHttp(a.L)) map[a.K] = a;
                Prune();
            }
            catch { }
        }

        public void Save()
        {
            try
            {
                string json = Json().Serialize(Snapshot());
                string tmp = Paths.Articles + ".tmp";
                File.WriteAllText(tmp, json, new UTF8Encoding(false));
                if (File.Exists(Paths.Articles)) File.Delete(Paths.Articles);
                File.Move(tmp, Paths.Articles);
            }
            catch { }
        }

        public static Settings LoadCfg()
        {
            try
            {
                if (File.Exists(Paths.Config))
                {
                    Settings s = Json().Deserialize<Settings>(File.ReadAllText(Paths.Config, Encoding.UTF8));
                    if (s != null)
                    {
                        if (s.Disabled == null) s.Disabled = new List<string>();
                        if (s.Read == null) s.Read = new List<string>();
                        if (s.RefreshMin < 5) s.RefreshMin = 30;
                        if (s.Lang != "es" && s.Lang != "en") s.Lang = "todos";
                        return s;
                    }
                }
            }
            catch { }
            return new Settings();
        }

        public static void SaveCfg(Settings s)
        {
            try { File.WriteAllText(Paths.Config, Json().Serialize(s), new UTF8Encoding(false)); }
            catch { }
        }
    }

    // ------------------------------------------------------------------ estilo
    static class UI
    {
        public static float S = 1f;
        public static int Z(int v) { return (int)Math.Round(v * S); }

        public static Color Hex(int rgb) { return Color.FromArgb(255, (rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255); }
        public static readonly Color Bg = Hex(0x0E1116), Side = Hex(0x12161C), Card = Hex(0x181D25), CardHover = Hex(0x202733),
            Line = Hex(0x2A313C), Text = Hex(0xE9EDF2), Dim = Hex(0x97A1AF), Faint = Hex(0x6B7584), Accent = Hex(0x4DA3FF);

        public static Font FTitle, FMeta, FSum, FNav, FHead, FBrand, FBtn, FBig;

        public static void InitFonts()
        {
            FTitle = new Font("Segoe UI Semibold", 11.25f);
            FMeta = new Font("Segoe UI", 8.5f);
            FSum = new Font("Segoe UI", 9.25f);
            FNav = new Font("Segoe UI", 10f);
            FHead = new Font("Segoe UI Semibold", 10.5f);
            FBrand = new Font("Segoe UI Semibold", 13.5f);
            FBtn = new Font("Segoe UI", 9.25f);
            FBig = new Font("Segoe UI", 12f);
        }

        public static Color CatColor(string c)
        {
            switch (c)
            {
                case Cats.IA: return Hex(0xB48CFF);
                case Cats.Cel: return Hex(0x4DD4A8);
                case Cats.Hw: return Hex(0xFFA94D);
                case Cats.Sw: return Hex(0x4DA3FF);
                case Cats.Juegos: return Hex(0xFF6FA5);
                case Cats.Gratis: return Hex(0x8CE04A);
                case Cats.Seg: return Hex(0xFF6B6B);
                case Cats.Oficial: return Hex(0x5FD8E8);
                case "Nuevas": return Hex(0xFFD43B);
                default: return Hex(0x9AA7B8);
            }
        }

        public static GraphicsPath Round(Rectangle r, int rad)
        {
            GraphicsPath p = new GraphicsPath();
            int d = rad * 2;
            if (d > r.Width) d = r.Width;
            if (d > r.Height) d = r.Height;
            if (d < 2) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void FillRound(Graphics g, Rectangle r, int rad, Color c)
        {
            using (GraphicsPath p = Round(r, rad))
            using (SolidBrush b = new SolidBrush(c))
                g.FillPath(b, p);
        }

        public const TextFormatFlags OneLine = TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter;
        public const TextFormatFlags Multi = TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.TextBoxControl;

        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int val, int size);
        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] static extern int SetWindowTheme(IntPtr hwnd, string app, string id);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, string l);
        [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
        [DllImport("user32.dll")] public static extern bool DestroyIcon(IntPtr h);

        public static void DarkTitle(Form f)
        {
            try { int v = 1; if (DwmSetWindowAttribute(f.Handle, 20, ref v, 4) != 0) DwmSetWindowAttribute(f.Handle, 19, ref v, 4); } catch { }
        }
        public static void DarkScroll(Control c)
        {
            try { SetWindowTheme(c.Handle, "DarkMode_Explorer", null); } catch { }
        }

        public static Bitmap Logo(int size)
        {
            Bitmap b = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(b))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);
                Rectangle r = new Rectangle(0, 0, size, size);
                using (GraphicsPath p = Round(new Rectangle(0, 0, size - 1, size - 1), Math.Max(2, size / 5)))
                using (LinearGradientBrush br = new LinearGradientBrush(r, Hex(0x3D8BFF), Hex(0x8A5CFF), 45f))
                    g.FillPath(br, p);
                // tres lineas tipo "titulares" + punto
                float u = size / 16f;
                using (SolidBrush w = new SolidBrush(Color.White))
                {
                    g.FillRectangle(w, 3.5f * u, 4f * u, 9f * u, 2f * u);
                    g.FillRectangle(w, 3.5f * u, 7.25f * u, 6f * u, 1.6f * u);
                    g.FillRectangle(w, 3.5f * u, 10.25f * u, 9f * u, 1.6f * u);
                    g.FillEllipse(w, 10.6f * u, 6.9f * u, 2.3f * u, 2.3f * u);
                }
            }
            return b;
        }

        public static Icon AppIcon(int size)
        {
            using (Bitmap b = Logo(size))
            {
                IntPtr h = b.GetHicon();
                try { using (Icon tmp = Icon.FromHandle(h)) return (Icon)tmp.Clone(); }
                finally { DestroyIcon(h); }
            }
        }

        public static void WriteIco(string path)
        {
            int[] sizes = { 16, 24, 32, 48, 64, 256 };
            List<byte[]> pngs = new List<byte[]>();
            foreach (int s in sizes)
                using (Bitmap b = Logo(s))
                using (MemoryStream ms = new MemoryStream()) { b.Save(ms, ImageFormat.Png); pngs.Add(ms.ToArray()); }
            using (FileStream fs = new FileStream(path, FileMode.Create))
            using (BinaryWriter w = new BinaryWriter(fs))
            {
                w.Write((short)0); w.Write((short)1); w.Write((short)sizes.Length);
                int off = 6 + 16 * sizes.Length;
                for (int i = 0; i < sizes.Length; i++)
                {
                    w.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i]));
                    w.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i]));
                    w.Write((byte)0); w.Write((byte)0);
                    w.Write((short)1); w.Write((short)32);
                    w.Write(pngs[i].Length); w.Write(off);
                    off += pngs[i].Length;
                }
                foreach (byte[] p in pngs) w.Write(p);
            }
        }
    }

    // ------------------------------------------------------------------ imagen de la pagina de la noticia
    // Muchas fuentes no ponen imagen en su RSS. Para esas se lee el principio de la pagina de la noticia
    // y se toma la imagen que la propia web declara para compartir (og:image / twitter:image).
    static class PageImg
    {
        const string Tags = @"(?:og:image(?::secure_url|:url)?|twitter:image(?::src)?)";
        static readonly Regex rxA = new Regex(@"<meta\b[^>]*?(?:property|name)\s*=\s*[""']" + Tags + @"[""'][^>]*?content\s*=\s*[""']([^""']+)[""']", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        static readonly Regex rxB = new Regex(@"<meta\b[^>]*?content\s*=\s*[""']([^""']+)[""'][^>]*?(?:property|name)\s*=\s*[""']" + Tags + @"[""']", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        /// <summary>Devuelve la direccion de la imagen o null. Bloquea: llamar desde un hilo de trabajo.</summary>
        public static string Find(string pageUrl)
        {
            if (!Net.IsHttp(pageUrl)) return null;
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(pageUrl);
            req.UserAgent = Net.UA;
            req.Accept = "text/html,application/xhtml+xml;q=0.9,*/*;q=0.5";
            req.Headers["Accept-Language"] = "es-ES,es;q=0.9,en;q=0.8";
            req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            req.Timeout = 10000; req.ReadWriteTimeout = 10000;
            req.AllowAutoRedirect = true; req.MaximumAutomaticRedirections = 5;
            string html;
            Uri final;
            using (WebResponse resp = req.GetResponse())
            using (Stream st = resp.GetResponseStream())
            using (MemoryStream ms = new MemoryStream())
            {
                final = resp.ResponseUri;
                byte[] buf = new byte[16384];
                int n;
                // Las etiquetas estan en la cabecera: basta con el principio de la pagina
                while (ms.Length < 400 * 1024 && (n = st.Read(buf, 0, buf.Length)) > 0) ms.Write(buf, 0, n);
                html = Encoding.UTF8.GetString(ms.GetBuffer(), 0, (int)ms.Length);
            }
            Match m = rxA.Match(html);
            if (!m.Success) m = rxB.Match(html);
            if (!m.Success) return null;
            string u = WebUtility.HtmlDecode(m.Groups[1].Value.Trim());
            Uri abs;
            if (!Uri.TryCreate(final, u, out abs)) return null;
            return Net.IsHttp(abs.AbsoluteUri) ? abs.AbsoluteUri : null;
        }
    }

    // ------------------------------------------------------------------ miniaturas (descarga perezosa)
    static class Thumbs
    {
        static readonly Dictionary<string, Bitmap> cache = new Dictionary<string, Bitmap>();
        static readonly Queue<string> order = new Queue<string>();
        static readonly HashSet<string> pending = new HashSet<string>();
        static readonly LinkedList<string> todo = new LinkedList<string>();
        static readonly object lk = new object();
        static int workers;
        public static Control Owner;
        public static int W = 160, H = 100;

        static readonly HashSet<string> tried = new HashSet<string>();                  // noticias cuya pagina ya se consulto
        static readonly Dictionary<string, Article> lookups = new Dictionary<string, Article>();
        const string PagePrefix = "pagina|";

        // Solo desde el hilo de la interfaz. Si la noticia no trae imagen, la busca una vez en su pagina.
        public static Bitmap For(Article a)
        {
            if (!string.IsNullOrEmpty(a.I)) return Get(a.I);
            if (string.IsNullOrEmpty(a.L) || !tried.Add(a.K)) return null;
            lock (lk) lookups[PagePrefix + a.L] = a;
            Get(PagePrefix + a.L);
            return null;
        }

        // WebP y otros formatos que GDI+ no lee: se decodifican con los codecs de imagen de Windows (WIC)
        public static Bitmap Wic(byte[] d)
        {
            using (MemoryStream ms = new MemoryStream(d))
            {
                System.Windows.Media.Imaging.BitmapDecoder dec = System.Windows.Media.Imaging.BitmapDecoder.Create(ms,
                    System.Windows.Media.Imaging.BitmapCreateOptions.PreservePixelFormat, System.Windows.Media.Imaging.BitmapCacheOption.OnLoad);
                System.Windows.Media.Imaging.FormatConvertedBitmap src = new System.Windows.Media.Imaging.FormatConvertedBitmap(
                    dec.Frames[0], System.Windows.Media.PixelFormats.Bgra32, null, 0);
                int w = src.PixelWidth, h = src.PixelHeight;
                if (w < 1 || h < 1 || (long)w * h > 40000000L) return null;
                Bitmap b = new Bitmap(w, h, PixelFormat.Format32bppArgb);
                BitmapData bd = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
                try { src.CopyPixels(new System.Windows.Int32Rect(0, 0, w, h), bd.Scan0, bd.Stride * h, bd.Stride); }
                finally { b.UnlockBits(bd); }
                return b;
            }
        }

        // Solo desde el hilo de la interfaz. null = aun no hay imagen (o fallo).
        public static Bitmap Get(string url)
        {
            Bitmap b;
            if (cache.TryGetValue(url, out b)) return b;
            lock (lk)
            {
                if (pending.Add(url))
                {
                    todo.AddFirst(url);
                    if (todo.Count > 80) { pending.Remove(todo.Last.Value); todo.RemoveLast(); }
                    if (workers < 5)
                    {
                        workers++;
                        Thread t = new Thread(Work);
                        t.IsBackground = true;
                        t.Start();
                    }
                }
            }
            return null;
        }

        static Bitmap Cover(Image img, int w, int h)
        {
            Bitmap b = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(b))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                float sc = Math.Max((float)w / img.Width, (float)h / img.Height);
                float sw = w / sc, sh = h / sc;
                RectangleF src = new RectangleF((img.Width - sw) / 2f, (img.Height - sh) / 3f, sw, sh);
                using (ImageAttributes ia = new ImageAttributes())
                {
                    ia.SetWrapMode(WrapMode.TileFlipXY);
                    g.DrawImage(img, new Rectangle(0, 0, w, h), src.X, src.Y, src.Width, src.Height, GraphicsUnit.Pixel, ia);
                }
            }
            return b;
        }

        static void Work()
        {
            while (true)
            {
                string url;
                lock (lk)
                {
                    if (todo.Count == 0) { workers--; return; }
                    url = todo.First.Value;
                    todo.RemoveFirst();
                }
                if (url.StartsWith(PagePrefix, StringComparison.Ordinal))
                {
                    string found = null;
                    try { found = PageImg.Find(url.Substring(PagePrefix.Length)); } catch { }
                    Control po = Owner;
                    string key = url, f = found;
                    try
                    {
                        if (po != null && po.IsHandleCreated && !po.IsDisposed)
                            po.BeginInvoke((MethodInvoker)delegate
                            {
                                Article a;
                                lock (lk) { pending.Remove(key); lookups.TryGetValue(key, out a); lookups.Remove(key); }
                                if (a != null && f != null && string.IsNullOrEmpty(a.I)) { a.I = f; po.Invalidate(); }
                            });
                    }
                    catch { }
                    continue;
                }
                Bitmap bmp = null;
                try
                {
                    byte[] d = Net.Download(url, 6 * 1024 * 1024, 12000, "image/jpeg,image/png,image/webp;q=0.9,image/*;q=0.8,*/*;q=0.5");
                    Image img = null;
                    try { img = Image.FromStream(new MemoryStream(d)); }
                    catch { img = null; }
                    if (img == null) img = Wic(d);
                    if (img != null)
                        using (img)
                            if (img.Width >= 80 && img.Height >= 50) bmp = Cover(img, W, H);
                }
                catch { bmp = null; }

                Control o = Owner;
                string u = url; Bitmap res = bmp;
                try
                {
                    if (o != null && o.IsHandleCreated && !o.IsDisposed)
                        o.BeginInvoke((MethodInvoker)delegate
                        {
                            cache[u] = res;
                            order.Enqueue(u);
                            lock (lk) pending.Remove(u);
                            while (order.Count > 600)
                            {
                                string old = order.Dequeue();
                                Bitmap ob;
                                if (cache.TryGetValue(old, out ob)) { cache.Remove(old); if (ob != null) ob.Dispose(); }
                            }
                            if (res != null) o.Invalidate();
                        });
                }
                catch { }
            }
        }
    }

    // ------------------------------------------------------------------ controles
    class FlatBtn : Control
    {
        public bool Selected, Primary;
        bool hover, down;
        public FlatBtn()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand;
            Font = UI.FBtn;
        }
        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { down = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : UI.Bg);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color bg, fg = UI.Text;
            if (Primary) bg = down ? UI.Hex(0x3A86DB) : hover ? UI.Hex(0x66B2FF) : UI.Accent;
            else if (Selected) bg = UI.Hex(0x263348);
            else bg = down ? UI.Line : hover ? UI.CardHover : UI.Card;
            if (Primary) fg = UI.Hex(0x06121F);
            else if (!Selected && !hover) fg = UI.Dim;
            if (!Enabled) { bg = UI.Card; fg = UI.Faint; }
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            UI.FillRound(g, r, UI.Z(7), bg);
            if (Selected && !Primary)
                using (GraphicsPath p = UI.Round(r, UI.Z(7)))
                using (Pen pen = new Pen(UI.Accent, 1f)) g.DrawPath(pen, p);
            TextRenderer.DrawText(g, Text, Font, ClientRectangle, fg,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
        }
    }

    class NavItem : Control
    {
        public bool Selected;
        public string CountText = "";
        public Color Dot = UI.Dim;
        bool hover;
        public NavItem()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand;
            Font = UI.FNav;
        }
        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(UI.Side);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = new Rectangle(UI.Z(10), UI.Z(2), Width - UI.Z(20), Height - UI.Z(4));
            if (Selected) UI.FillRound(g, r, UI.Z(8), UI.Hex(0x222B3A));
            else if (hover) UI.FillRound(g, r, UI.Z(8), UI.Hex(0x1A202A));
            int ds = UI.Z(8);
            using (SolidBrush b = new SolidBrush(Dot)) g.FillEllipse(b, r.X + UI.Z(12), r.Y + (r.Height - ds) / 2, ds, ds);
            int cw = 0;
            if (CountText.Length > 0)
            {
                cw = TextRenderer.MeasureText(g, CountText, UI.FMeta, new Size(999, 99), TextFormatFlags.NoPadding).Width;
                TextRenderer.DrawText(g, CountText, UI.FMeta, new Rectangle(r.Right - cw - UI.Z(12), r.Y, cw + UI.Z(2), r.Height), Selected ? UI.Dim : UI.Faint, UI.OneLine);
            }
            Rectangle tr = new Rectangle(r.X + UI.Z(30), r.Y, r.Width - UI.Z(48) - cw, r.Height);
            TextRenderer.DrawText(g, Text, Font, tr, Selected ? UI.Text : (hover ? UI.Text : UI.Dim), UI.OneLine);
        }
    }

    class SearchBox : Panel
    {
        public TextBox Box = new TextBox();
        public SearchBox()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Box.BorderStyle = BorderStyle.None;
            Box.BackColor = UI.Card;
            Box.ForeColor = UI.Text;
            Box.Font = UI.FNav;
            Controls.Add(Box);
            Box.HandleCreated += delegate { UI.SendMessage(Box.Handle, 0x1501, (IntPtr)1, "Buscar en las noticias…"); };
            Box.GotFocus += delegate { Invalidate(); };
            Box.LostFocus += delegate { Invalidate(); };
            Click += delegate { Box.Focus(); };
            Cursor = Cursors.IBeam;
        }
        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            Box.SetBounds(UI.Z(34), (Height - Box.PreferredHeight) / 2, Width - UI.Z(46), Box.PreferredHeight);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : UI.Bg);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            UI.FillRound(g, r, UI.Z(8), UI.Card);
            using (GraphicsPath p = UI.Round(r, UI.Z(8)))
            using (Pen pen = new Pen(Box.Focused ? UI.Accent : UI.Line, 1f)) g.DrawPath(pen, p);
            // lupa
            int cx = UI.Z(18), cy = Height / 2, rr = UI.Z(5);
            using (Pen pen = new Pen(UI.Dim, UI.S * 1.6f))
            {
                g.DrawEllipse(pen, cx - rr - 1, cy - rr - 1, rr * 2, rr * 2);
                g.DrawLine(pen, cx + rr - 2, cy + rr - 2, cx + rr + UI.Z(3), cy + rr + UI.Z(3));
            }
        }
    }

    class Row
    {
        public Article A;
        public string Header;
        public int Y, H;
    }

    class NewsList : Control
    {
        readonly VScrollBar sb = new VScrollBar();
        List<Row> rows = new List<Row>();
        int total, scroll, hover = -1;
        public string EmptyText = "";
        public Func<Article, bool> IsRead, IsNew;
        public event Action<Article> OpenArticle;
        public event Action<Article, Point> ContextArticle;

        public NewsList()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            BackColor = UI.Bg;
            sb.Dock = DockStyle.Right;
            sb.Scroll += delegate { SetScroll(sb.Value, false); };
            sb.HandleCreated += delegate { UI.DarkScroll(sb); };
            Controls.Add(sb);
            TabStop = true;
        }

        int HeadH { get { return UI.Z(44); } }
        int CardH { get { return UI.Z(124); } }
        int Gap { get { return UI.Z(8); } }

        public void SetRows(List<Row> r, bool keepScroll)
        {
            rows = r;
            int y = UI.Z(6);
            foreach (Row row in rows)
            {
                row.Y = y;
                row.H = row.A == null ? HeadH : CardH + Gap;
                y += row.H;
            }
            total = y + UI.Z(16);
            hover = -1;
            if (!keepScroll) scroll = 0;
            FixScroll();
            Invalidate();
        }

        void FixScroll()
        {
            int max = Math.Max(0, total - ClientSize.Height);
            if (scroll > max) scroll = max;
            if (scroll < 0) scroll = 0;
            sb.Visible = max > 0;
            if (max > 0)
            {
                sb.Minimum = 0;
                sb.LargeChange = Math.Max(1, ClientSize.Height);
                sb.SmallChange = UI.Z(60);
                sb.Maximum = Math.Max(0, total - 1);
                sb.Value = Math.Min(scroll, Math.Max(0, sb.Maximum - sb.LargeChange + 1));
            }
        }

        void SetScroll(int v, bool syncBar)
        {
            int old = scroll;
            scroll = v;
            int max = Math.Max(0, total - ClientSize.Height);
            if (scroll > max) scroll = max;
            if (scroll < 0) scroll = 0;
            if (syncBar && sb.Visible) sb.Value = Math.Min(scroll, Math.Max(0, sb.Maximum - sb.LargeChange + 1));
            if (old != scroll) { UpdateHover(PointToClient(MousePosition)); Invalidate(); }
        }

        protected override void OnResize(EventArgs e) { base.OnResize(e); FixScroll(); }
        protected override void OnMouseWheel(MouseEventArgs e) { SetScroll(scroll - e.Delta * UI.Z(110) / 120, true); base.OnMouseWheel(e); }
        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); if (!Focused && Form.ActiveForm == FindForm() && !(FindForm().ActiveControl is TextBox)) Focus(); }
        protected override bool IsInputKey(Keys k) { return k == Keys.Up || k == Keys.Down || k == Keys.PageDown || k == Keys.PageUp || k == Keys.Home || k == Keys.End || base.IsInputKey(k); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            switch (e.KeyCode)
            {
                case Keys.Down: SetScroll(scroll + UI.Z(66), true); break;
                case Keys.Up: SetScroll(scroll - UI.Z(66), true); break;
                case Keys.PageDown: case Keys.Space: SetScroll(scroll + ClientSize.Height - UI.Z(60), true); break;
                case Keys.PageUp: SetScroll(scroll - ClientSize.Height + UI.Z(60), true); break;
                case Keys.Home: SetScroll(0, true); break;
                case Keys.End: SetScroll(total, true); break;
            }
            base.OnKeyDown(e);
        }

        int ContentW { get { return ClientSize.Width - (sb.Visible ? sb.Width : 0); } }

        Rectangle CardRect(Row r)
        {
            int w = Math.Min(ContentW - UI.Z(32), UI.Z(1100));
            return new Rectangle(UI.Z(16), r.Y - scroll, w, CardH);
        }

        int FirstVisible()
        {
            int lo = 0, hi = rows.Count - 1, res = rows.Count;
            while (lo <= hi)
            {
                int mid = (lo + hi) / 2;
                if (rows[mid].Y + rows[mid].H > scroll) { res = mid; hi = mid - 1; } else lo = mid + 1;
            }
            return res;
        }

        int HitTest(Point p)
        {
            for (int i = FirstVisible(); i < rows.Count; i++)
            {
                Row r = rows[i];
                if (r.Y - scroll > ClientSize.Height) break;
                if (r.A != null && CardRect(r).Contains(p)) return i;
            }
            return -1;
        }

        void UpdateHover(Point p)
        {
            int h = ClientRectangle.Contains(p) ? HitTest(p) : -1;
            if (h != hover) { hover = h; Cursor = h >= 0 ? Cursors.Hand : Cursors.Default; Invalidate(); }
        }

        protected override void OnMouseMove(MouseEventArgs e) { UpdateHover(e.Location); base.OnMouseMove(e); }
        protected override void OnMouseLeave(EventArgs e) { if (hover != -1) { hover = -1; Invalidate(); } base.OnMouseLeave(e); }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            int h = HitTest(e.Location);
            if (h < 0) return;
            if (e.Button == MouseButtons.Left) { if (OpenArticle != null) OpenArticle(rows[h].A); Invalidate(); }
            else if (e.Button == MouseButtons.Right && ContextArticle != null) ContextArticle(rows[h].A, e.Location);
        }

        static string Initials(string s)
        {
            string r = "";
            foreach (string w in s.Split(new char[] { ' ', '.', '(', ')', '-' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (char.IsLetterOrDigit(w[0])) r += char.ToUpperInvariant(w[0]);
                if (r.Length == 2) break;
            }
            return r;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(UI.Bg);
            if (rows.Count == 0)
            {
                TextRenderer.DrawText(g, EmptyText, UI.FBig, ClientRectangle, UI.Dim,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
                return;
            }
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int pad = UI.Z(12);
            for (int i = FirstVisible(); i < rows.Count; i++)
            {
                Row r = rows[i];
                int y = r.Y - scroll;
                if (y > ClientSize.Height) break;
                if (r.A == null)
                {
                    TextRenderer.DrawText(g, r.Header, UI.FHead, new Rectangle(UI.Z(20), y + UI.Z(8), ContentW - UI.Z(40), r.H - UI.Z(10)), UI.Dim, UI.OneLine);
                    continue;
                }
                Article a = r.A;
                Rectangle c = CardRect(r);
                bool isNew = IsNew != null && IsNew(a), read = IsRead != null && IsRead(a);
                UI.FillRound(g, c, UI.Z(10), i == hover ? UI.CardHover : UI.Card);
                Color cc = UI.CatColor(a.C);
                if (isNew)
                    UI.FillRound(g, new Rectangle(c.X, c.Y + UI.Z(14), UI.Z(4), c.Height - UI.Z(28)), UI.Z(2), UI.CatColor("Nuevas"));

                int x = c.X + pad + UI.Z(4);
                if (c.Width > UI.Z(520))
                {
                    Rectangle tr = new Rectangle(c.X + pad, c.Y + pad, Thumbs.W, Thumbs.H);
                    Bitmap bmp = Thumbs.For(a);
                    using (GraphicsPath tp = UI.Round(tr, UI.Z(7)))
                    {
                        if (bmp != null)
                        {
                            Region old = g.Clip;
                            g.SetClip(tp, CombineMode.Intersect);
                            g.DrawImageUnscaled(bmp, tr.X, tr.Y);
                            g.Clip = old;
                        }
                        else
                        {
                            // Sin imagen: recuadro con el color de la seccion y el nombre de la fuente (pedido del usuario)
                            using (LinearGradientBrush b = new LinearGradientBrush(new Rectangle(tr.X, tr.Y - 1, tr.Width, tr.Height + 2),
                                Color.FromArgb(255, cc.R * 38 / 100 + 14, cc.G * 38 / 100 + 16, cc.B * 38 / 100 + 20),
                                Color.FromArgb(255, cc.R * 14 / 100 + 14, cc.G * 14 / 100 + 16, cc.B * 14 / 100 + 20), LinearGradientMode.ForwardDiagonal))
                                g.FillPath(b, tp);
                            Region oldp = g.Clip;
                            g.SetClip(tp, CombineMode.Intersect);
                            using (SolidBrush b = new SolidBrush(cc)) g.FillRectangle(b, tr.X, tr.Bottom - UI.Z(4), tr.Width, UI.Z(4));
                            g.Clip = oldp;
                            TextFormatFlags pf = TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis;
                            int pw = tr.Width - UI.Z(16);
                            Size ps = TextRenderer.MeasureText(g, a.Src, UI.FTitle, new Size(pw, tr.Height), pf);
                            int ph = Math.Min(ps.Height, tr.Height - UI.Z(18));
                            TextRenderer.DrawText(g, a.Src, UI.FTitle, new Rectangle(tr.X + UI.Z(8), tr.Y + (tr.Height - UI.Z(4) - ph) / 2, pw, ph),
                                Color.FromArgb(255, cc.R / 3 + 170, cc.G / 3 + 170, cc.B / 3 + 170), pf);
                        }
                    }
                    x = tr.Right + UI.Z(14);
                }
                int w = c.Right - pad - x;
                if (w < 40) continue;

                // linea de datos: fuente · hace cuanto · categoria
                int my = c.Y + pad - UI.Z(1), mh = UI.Z(18), mx = x;
                TextFormatFlags mf = TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter;
                string rightTxt = (isNew ? "NUEVA" : "");
                int rw = rightTxt.Length > 0 ? TextRenderer.MeasureText(g, rightTxt, UI.FMeta, new Size(999, 99), mf).Width : 0;
                string[] parts = { a.Src, "  ·  " + Txt.Ago(new DateTime(a.D, DateTimeKind.Utc)) + (a.Lg == "en" ? (Tr.On && a.TE != null ? "  ·  traducida" : "  ·  EN") : "") + "  ·  ", a.C };
                Color[] cols = { UI.Text, UI.Faint, cc };
                for (int k = 0; k < 3; k++)
                {
                    int pw = TextRenderer.MeasureText(g, parts[k], UI.FMeta, new Size(999, 99), mf).Width;
                    int room = x + w - rw - UI.Z(8) - mx;
                    if (room <= 10) break;
                    TextRenderer.DrawText(g, parts[k], UI.FMeta, new Rectangle(mx, my, Math.Min(pw, room), mh), cols[k], mf | TextFormatFlags.EndEllipsis);
                    mx += pw;
                }
                if (rw > 0) TextRenderer.DrawText(g, rightTxt, UI.FMeta, new Rectangle(x + w - rw, my, rw, mh), UI.CatColor("Nuevas"), mf);

                string aT = Tr.T(a), aS = Tr.S(a);
                bool hasSum = !string.IsNullOrEmpty(aS);
                int lineT = UI.FTitle.Height;
                Rectangle tRect = new Rectangle(x, c.Y + pad + UI.Z(20), w, lineT * (hasSum ? 2 : 3) + 2);
                TextRenderer.DrawText(g, aT, UI.FTitle, tRect, read ? UI.Dim : UI.Text, UI.Multi);
                if (hasSum)
                {
                    int used = TextRenderer.MeasureText(g, aT, UI.FTitle, new Size(w, 9999), UI.Multi).Height;
                    if (used > tRect.Height) used = tRect.Height;
                    int sy = tRect.Y + used + UI.Z(4);
                    int lines = (c.Bottom - pad + UI.Z(2) - sy) / UI.FSum.Height;
                    if (lines > 0)
                        TextRenderer.DrawText(g, aS, UI.FSum, new Rectangle(x, sy, w, lines * UI.FSum.Height + 1), read ? UI.Faint : UI.Dim, UI.Multi);
                }
            }
        }
    }

    // ------------------------------------------------------------------ menus oscuros
    class DarkColors : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground { get { return UI.Card; } }
        public override Color MenuBorder { get { return UI.Line; } }
        public override Color MenuItemBorder { get { return UI.CardHover; } }
        public override Color MenuItemSelected { get { return UI.CardHover; } }
        public override Color MenuItemSelectedGradientBegin { get { return UI.CardHover; } }
        public override Color MenuItemSelectedGradientEnd { get { return UI.CardHover; } }
        public override Color MenuItemPressedGradientBegin { get { return UI.CardHover; } }
        public override Color MenuItemPressedGradientEnd { get { return UI.CardHover; } }
        public override Color ImageMarginGradientBegin { get { return UI.Card; } }
        public override Color ImageMarginGradientMiddle { get { return UI.Card; } }
        public override Color ImageMarginGradientEnd { get { return UI.Card; } }
        public override Color SeparatorDark { get { return UI.Line; } }
        public override Color SeparatorLight { get { return UI.Line; } }
        public override Color CheckBackground { get { return UI.Card; } }
        public override Color CheckSelectedBackground { get { return UI.CardHover; } }
        public override Color CheckPressedBackground { get { return UI.CardHover; } }
        public override Color ButtonSelectedBorder { get { return UI.Line; } }
    }

    class DarkRenderer : ToolStripProfessionalRenderer
    {
        public DarkRenderer() : base(new DarkColors()) { RoundedEdges = false; }
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? UI.Text : UI.Faint;
            base.OnRenderItemText(e);
        }
        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e) { e.ArrowColor = UI.Dim; base.OnRenderArrow(e); }
        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = e.ImageRectangle;
            int cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2, u = Math.Max(3, r.Height / 5);
            using (Pen p = new Pen(UI.Accent, UI.S * 1.8f))
                g.DrawLines(p, new Point[] { new Point(cx - u - 1, cy), new Point(cx - 1, cy + u), new Point(cx + u + 2, cy - u) });
        }
    }

    // ------------------------------------------------------------------ ventana de fuentes
    class SourcesForm : Form
    {
        readonly ListView lv = new ListView();
        bool loading;
        public bool Changed;
        readonly Settings cfg;

        public SourcesForm(List<Source> sources, Settings cfg)
        {
            this.cfg = cfg;
            Text = "Fuentes de noticias";
            Font = UI.FBtn;
            BackColor = UI.Bg; ForeColor = UI.Text;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(UI.Z(720), UI.Z(560));
            MinimumSize = new Size(UI.Z(520), UI.Z(360));
            ShowIcon = false; ShowInTaskbar = false; MinimizeBox = false; MaximizeBox = false;

            Label info = new Label();
            info.Dock = DockStyle.Top; info.Height = UI.Z(46); info.Padding = new Padding(UI.Z(12), UI.Z(8), UI.Z(12), 0);
            info.ForeColor = UI.Dim;
            int ok = sources.Count(s => s.Count >= 0);
            info.Text = "Desmarque una fuente para dejar de consultarla. Respondieron " + ok + " de " + sources.Count(s => s.Enabled) +
                " fuentes activas en la última actualización.";

            lv.Dock = DockStyle.Fill; lv.View = View.Details; lv.CheckBoxes = true; lv.FullRowSelect = true;
            lv.BackColor = UI.Card; lv.ForeColor = UI.Text; lv.BorderStyle = BorderStyle.None; lv.HeaderStyle = ColumnHeaderStyle.Nonclickable;
            lv.OwnerDraw = true;
            lv.DrawColumnHeader += delegate(object s, DrawListViewColumnHeaderEventArgs e)
            {
                using (SolidBrush b = new SolidBrush(UI.Side)) e.Graphics.FillRectangle(b, e.Bounds);
                Rectangle r = e.Bounds; r.X += UI.Z(6); r.Width -= UI.Z(6);
                TextRenderer.DrawText(e.Graphics, e.Header.Text, lv.Font, r, UI.Dim, UI.OneLine);
            };
            lv.DrawItem += delegate(object s, DrawListViewItemEventArgs e) { e.DrawDefault = true; };
            lv.DrawSubItem += delegate(object s, DrawListViewSubItemEventArgs e) { e.DrawDefault = true; };
            lv.Columns.Add("Fuente", UI.Z(230));
            lv.Columns.Add("Categoría", UI.Z(110));
            lv.Columns.Add("Idioma", UI.Z(70));
            lv.Columns.Add("Noticias", UI.Z(70));
            lv.Columns.Add("Estado", UI.Z(200));
            lv.HandleCreated += delegate { UI.DarkScroll(lv); };

            loading = true;
            foreach (Source s in sources.OrderBy(x => x.Lang == "es" ? 0 : 1).ThenBy(x => x.Name))
            {
                ListViewItem it = new ListViewItem(s.Name + (s.Custom ? "  (propia)" : ""));
                it.SubItems.Add(s.Cat);
                it.SubItems.Add(s.Lang == "es" ? "Español" : "Inglés");
                it.SubItems.Add(s.Count >= 0 ? s.Count.ToString() : "—");
                it.SubItems.Add(s.Enabled ? s.Status : "Desactivada");
                it.Checked = s.Enabled;
                it.Tag = s;
                if (s.Enabled && s.Count < 0 && s.Status != "Sin consultar") it.ForeColor = UI.Hex(0xFF8A8A);
                lv.Items.Add(it);
            }
            loading = false;
            lv.ItemChecked += delegate(object s, ItemCheckedEventArgs e)
            {
                if (loading) return;
                Source src = (Source)e.Item.Tag;
                src.Enabled = e.Item.Checked;
                cfg.Disabled.Remove(src.Url);
                if (!src.Enabled) cfg.Disabled.Add(src.Url);
                e.Item.SubItems[4].Text = src.Enabled ? src.Status : "Desactivada";
                Changed = true;
            };

            Panel bottom = new Panel();
            bottom.Dock = DockStyle.Bottom; bottom.Height = UI.Z(56); bottom.BackColor = UI.Bg;
            FlatBtn own = new FlatBtn(); own.Text = "Agregar fuentes propias…"; own.SetBounds(UI.Z(12), UI.Z(11), UI.Z(200), UI.Z(34));
            own.Click += delegate
            {
                try { Sources.EnsureExtraFile(); Process.Start("notepad.exe", "\"" + Paths.Extra + "\""); }
                catch (Exception ex) { MessageBox.Show(this, ex.Message, Text); }
            };
            FlatBtn close = new FlatBtn(); close.Text = "Cerrar"; close.Primary = true;
            close.SetBounds(ClientSize.Width - UI.Z(122), UI.Z(11), UI.Z(110), UI.Z(34));
            close.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            close.Click += delegate { Close(); };
            bottom.Controls.Add(own); bottom.Controls.Add(close);

            Controls.Add(lv); Controls.Add(bottom); Controls.Add(info);
        }

        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); UI.DarkTitle(this); }
    }

    // ------------------------------------------------------------------ ventana principal
    class MainForm : Form
    {
        readonly Store store = new Store();
        readonly Settings cfg;
        readonly List<Source> sources;
        readonly HashSet<string> read;

        readonly NewsList list = new NewsList();
        readonly Panel side = new Panel(), top = new Panel();
        readonly Label status = new Label();
        readonly List<NavItem> nav = new List<NavItem>();
        readonly SearchBox search = new SearchBox();
        readonly FlatBtn btnRefresh = new FlatBtn(), btnGear = new FlatBtn(), btnRead = new FlatBtn(), btnTr = new FlatBtn();
        List<Article> shown = new List<Article>();   // las noticias que se ven ahora (seccion, idioma y busqueda actuales)
        readonly System.Windows.Forms.Timer tick = new System.Windows.Forms.Timer(), searchTimer = new System.Windows.Forms.Timer();
        readonly NotifyIcon tray = new NotifyIcon();
        readonly ContextMenuStrip gearMenu = new ContextMenuStrip(), itemMenu = new ContextMenuStrip(), trayMenu = new ContextMenuStrip();

        string cat = "Nuevas", query = "";   // al abrir se muestra la seccion Nuevas (pedido del usuario)
        volatile bool refreshing;
        bool startHidden, exiting;
        DateTime lastRefresh = DateTime.MinValue, lastTry = DateTime.MinValue;
        long newSince;
        int okSources = -1;
        Article ctxArticle;
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

        public MainForm(bool hidden)
        {
            startHidden = hidden;
            cfg = Store.LoadCfg();
            Az.Key = Az.Unprotect(cfg.AzKey); Az.Region = cfg.AzRegion ?? ""; Tr.On = cfg.Translate; Tr.BlockedUntil = cfg.TrBlockedUntil; Tr.WaitMin = cfg.TrWaitMin;
            read = new HashSet<string>(cfg.Read);
            sources = Sources.Default();
            sources.AddRange(Sources.LoadExtra());
            foreach (Source s in sources) if (cfg.Disabled.Contains(s.Url)) s.Enabled = false;
            newSince = cfg.LastClosed == 0 ? long.MaxValue : cfg.LastClosed;
            if (cfg.LastClosed == 0) cat = "Todas";   // la primera vez aun no hay "nuevas": se empieza en Todas

            Text = "Noticias Tech";
            Icon = UI.AppIcon(32);
            BackColor = UI.Bg; ForeColor = UI.Text; Font = UI.FBtn;
            StartPosition = FormStartPosition.CenterScreen;
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            ClientSize = new Size(Math.Min(UI.Z(1240), wa.Width - 40), Math.Min(UI.Z(800), wa.Height - 60));
            MinimumSize = new Size(UI.Z(900), UI.Z(520));
            KeyPreview = true;

            BuildSide();
            BuildTop();
            status.Dock = DockStyle.Bottom; status.Height = UI.Z(28); status.BackColor = UI.Bg; status.ForeColor = UI.Faint;
            status.Font = UI.FMeta; status.TextAlign = ContentAlignment.MiddleLeft; status.Padding = new Padding(UI.Z(18), 0, 0, 0);
            list.Dock = DockStyle.Fill;
            list.IsRead = delegate(Article a) { return read.Contains(a.K); };
            list.IsNew = delegate(Article a) { return a.F > newSince && !read.Contains(a.K); };
            list.OpenArticle += OpenArticle;
            list.ContextArticle += delegate(Article a, Point p) { ctxArticle = a; itemMenu.Show(list, p); };
            Thumbs.Owner = list; Thumbs.W = UI.Z(160); Thumbs.H = UI.Z(100);
            Controls.Add(list); Controls.Add(status); Controls.Add(top); Controls.Add(side);

            BuildMenus();

            tray.Icon = UI.AppIcon(16);
            tray.Text = "Noticias Tech";
            tray.Visible = true;
            tray.ContextMenuStrip = trayMenu;
            tray.MouseClick += delegate(object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left) ShowFromTray(); };
            tray.BalloonTipClicked += delegate { ShowFromTray(); };

            tick.Interval = 60000;
            tick.Tick += delegate
            {
                if (!refreshing && (DateTime.UtcNow - lastTry).TotalMinutes >= cfg.RefreshMin) StartRefresh();
                else
                {
                    // Si el traductor fallo o quedo a medias, reintentar cada minuto sin esperar a la proxima actualizacion
                    if (!refreshing && cfg.Translate && !Tr.Stopped && (DateTime.UtcNow - lastTrEnd).TotalMinutes >= 2 && Tr.Left(store) != "") StartTranslate();
                    if (Updater.ReadyVer != null && !Visible) { ApplyUpdate(true); return; }
                    if ((DateTime.UtcNow - lastUpdCheck).TotalHours >= 3) StartUpdateCheck(false);
                    UpdateStatus(null);
                    if (Visible) list.Invalidate();
                }
            };
            tick.Start();
            searchTimer.Interval = 220;
            searchTimer.Tick += delegate { searchTimer.Stop(); query = Txt.Norm(search.Box.Text.Trim()); Rebuild(false); };
            search.Box.TextChanged += delegate { searchTimer.Stop(); searchTimer.Start(); };

            store.Load();
            Rebuild(false);
            UpdateStatus(null);
        }

        // --- construccion
        void BuildSide()
        {
            side.Dock = DockStyle.Left; side.Width = UI.Z(218); side.BackColor = UI.Side;
            side.Paint += delegate(object s, PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                using (Bitmap logo = UI.Logo(UI.Z(30))) g.DrawImageUnscaled(logo, UI.Z(20), UI.Z(18));
                TextRenderer.DrawText(g, "Noticias Tech", UI.FBrand, new Rectangle(UI.Z(60), UI.Z(16), side.Width - UI.Z(64), UI.Z(34)), UI.Text, UI.OneLine);
                using (Pen p = new Pen(UI.Hex(0x1C222B))) g.DrawLine(p, side.Width - 1, 0, side.Width - 1, side.Height);
            };
            string[] names = new string[] { "Nuevas", "Todas" }.Concat(Cats.All).ToArray();
            int y = UI.Z(70);
            foreach (string n in names)
            {
                NavItem it = new NavItem();
                it.Text = n;
                it.Dot = n == "Todas" ? UI.Text : UI.CatColor(n);
                it.SetBounds(0, y, side.Width, UI.Z(40));
                it.Selected = n == cat;
                string name = n;
                it.Click += delegate { cat = name; foreach (NavItem x in nav) { x.Selected = x.Text == cat; x.Invalidate(); } Rebuild(false); list.Focus(); };
                side.Controls.Add(it);
                nav.Add(it);
                y += UI.Z(40);
                if (n == "Todas") y += UI.Z(12);
            }
        }

        void BuildTop()
        {
            top.Dock = DockStyle.Top; top.Height = UI.Z(64); top.BackColor = UI.Bg;
            top.Controls.Add(search);
            btnRefresh.Text = "Actualizar"; btnRefresh.Primary = true;
            btnRefresh.Click += delegate { StartRefresh(); };
            btnGear.Text = "Opciones  ▾";
            btnGear.Click += delegate { SyncMenu(); gearMenu.Show(btnGear, new Point(btnGear.Width - gearMenu.PreferredSize.Width, btnGear.Height + 4)); };
            btnRead.Text = "Marcar todas como leídas";
            btnRead.Click += delegate { foreach (Article a in shown) read.Add(a.K); SaveAll(); Rebuild(true); };
            btnTr.Text = "Traducir";
            btnTr.Click += delegate { ForceTranslate(); };
            top.Controls.Add(btnRefresh); top.Controls.Add(btnGear); top.Controls.Add(btnRead); top.Controls.Add(btnTr);
            top.Resize += delegate { LayoutTop(); };
            LayoutTop();
        }

        void LayoutTop()
        {
            int h = UI.Z(36), y = (top.Height - h) / 2 + UI.Z(2), w = top.Width;
            int gw = UI.Z(112), rw = UI.Z(104), tw = UI.Z(92), mw = UI.Z(186);
            int x = w - UI.Z(16) - gw;
            btnGear.SetBounds(x, y, gw, h);
            x -= UI.Z(8) + rw;
            btnRefresh.SetBounds(x, y, rw, h);
            x -= UI.Z(8) + mw;
            btnRead.SetBounds(x, y, mw, h);
            x -= UI.Z(20);
            x -= tw;
            btnTr.SetBounds(x, y, tw, h);
            int sw = Math.Min(UI.Z(420), x - UI.Z(16) - UI.Z(16));
            search.SetBounds(UI.Z(16), y, Math.Max(UI.Z(120), sw), h);
        }

        ToolStripMenuItem miStart, miTray, miTr;
        string trNote = "";
        DateTime lastTrEnd = DateTime.MinValue;

        // Boton "Traducir": olvida la espera tras un limite de Google y traduce ya lo que este en ingles
        void ForceTranslate()
        {
            if (!cfg.Translate) { cfg.Translate = true; Tr.On = true; Store.SaveCfg(cfg); Rebuild(true); }
            // Si Google acaba de rechazar, insistir solo alarga el corte: el boton espera 3 minutos entre intentos
            if (Tr.Stopped && (DateTime.UtcNow - new DateTime(Tr.LastBlockAt, DateTimeKind.Utc)).TotalMinutes < 3)
            {
                trNote = "Google acaba de rechazar el traductor; insistir alarga el corte. " + Tr.Note;
                UpdateStatus(null);
                return;
            }
            if (!Az.Ready) { Tr.BlockedUntil = 0; Tr.WaitMin = 0; }
            Az.Bad = false;
            lastTrEnd = DateTime.MinValue;
            int pend = Tr.Left(store) == "" ? 0 : 1;
            if (pend == 0) { trNote = "todas las noticias ya están traducidas"; UpdateStatus(null); return; }
            trNote = "traduciendo, faltan " + Tr.Left(store);
            UpdateStatus(null);
            StartTranslate();
        }

        void StartTranslate()
        {
            if (!cfg.Translate) { trNote = ""; UpdateStatus(null); return; }
            if (Tr.Stopped) { string pend = Tr.Left(store); trNote = pend == "" ? "" : "sin traducir: " + pend + " (" + Tr.Note + ")"; UpdateStatus(null); return; }
            DateTime last = DateTime.MinValue;
            Tr.Start(store,
                delegate
                {
                    if ((DateTime.UtcNow - last).TotalMilliseconds < 1200) return;
                    last = DateTime.UtcNow;
                    string left = Tr.Left(store);
                    Ui(delegate { trNote = "traduciendo, faltan " + left; UpdateStatus(null); if (Visible) list.Invalidate(); });
                },
                delegate
                {
                    store.Save();
                    string left = Tr.Left(store);
                    Ui(delegate
                    {
                        lastTrEnd = DateTime.UtcNow;
                        if (cfg.TrBlockedUntil != Tr.BlockedUntil || cfg.TrWaitMin != Tr.WaitMin) { cfg.TrBlockedUntil = Tr.BlockedUntil; cfg.TrWaitMin = Tr.WaitMin; Store.SaveCfg(cfg); }
                        trNote = left == "" ? "" : "sin traducir: " + left + " (" + (Tr.Note ?? "traductor no disponible") + ")";
                        UpdateStatus(null);
                        if (Visible) Rebuild(true);
                    });
                });
        }
        readonly List<ToolStripMenuItem> miEvery = new List<ToolStripMenuItem>();

        void BuildMenus()
        {
            DarkRenderer rnd = new DarkRenderer();
            foreach (ContextMenuStrip m in new ContextMenuStrip[] { gearMenu, itemMenu, trayMenu })
            {
                m.Renderer = rnd; m.Font = UI.FBtn; m.ShowImageMargin = false; m.ShowCheckMargin = m == gearMenu;
            }
            gearMenu.Items.Add("Fuentes de noticias…", null, delegate { ShowSources(); });
            gearMenu.Items.Add("Marcar todo como visto", null, delegate { newSince = DateTime.UtcNow.Ticks; Rebuild(true); });
            gearMenu.Items.Add(new ToolStripSeparator());
            ToolStripMenuItem every = new ToolStripMenuItem("Actualizar automáticamente cada");
            int[] mins = { 15, 30, 60, 180 };
            string[] labels = { "15 minutos", "30 minutos", "1 hora", "3 horas" };
            for (int i = 0; i < mins.Length; i++)
            {
                ToolStripMenuItem mi = new ToolStripMenuItem(labels[i]);
                mi.Tag = mins[i];
                mi.Click += delegate(object s, EventArgs e) { cfg.RefreshMin = (int)((ToolStripMenuItem)s).Tag; Store.SaveCfg(cfg); UpdateStatus(null); };
                miEvery.Add(mi);
                every.DropDownItems.Add(mi);
            }
            ToolStripDropDownMenu dd = (ToolStripDropDownMenu)every.DropDown;
            dd.Renderer = rnd; dd.ShowImageMargin = false; dd.ShowCheckMargin = true; dd.Font = UI.FBtn;
            gearMenu.Items.Add(every);
            miStart = new ToolStripMenuItem("Iniciar con Windows (en la bandeja)");
            miStart.Click += delegate { SetAutoStart(!GetAutoStart()); };
            gearMenu.Items.Add(miStart);
            miTray = new ToolStripMenuItem("Al cerrar, seguir en la bandeja y avisar de noticias");
            miTray.Click += delegate { cfg.KeepInTray = !cfg.KeepInTray; Store.SaveCfg(cfg); };
            gearMenu.Items.Add(miTray);
            miTr = new ToolStripMenuItem("Traducir al español las noticias en inglés");
            miTr.Click += delegate
            {
                cfg.Translate = !cfg.Translate; Tr.On = cfg.Translate; Store.SaveCfg(cfg);
                Rebuild(true);
                StartTranslate();
            };
            gearMenu.Items.Add(miTr);
            gearMenu.Items.Add("Traductor de Azure (clave propia)…", null, delegate { ShowAzure(); });
            gearMenu.Items.Add(new ToolStripSeparator());
            gearMenu.Items.Add("Buscar actualización de la app", null, delegate { StartUpdateCheck(true); });
            gearMenu.Items.Add("Acerca de", null, delegate
            {
                MessageBox.Show(this, "Noticias Tech " + Application.ProductVersion + "\r\nSe actualiza sola cuando se publica una versión nueva.\r\n\r\nReúne los titulares de " + sources.Count +
                    " fuentes de tecnología (RSS públicos).\r\nAl hacer clic en una noticia se abre en su navegador, en el sitio original.\r\n\r\nDatos guardados en:\r\n" + Paths.Dir,
                    "Acerca de", MessageBoxButtons.OK, MessageBoxIcon.Information);
            });

            itemMenu.Items.Add("Abrir en el navegador", null, delegate { if (ctxArticle != null) OpenArticle(ctxArticle); });
            itemMenu.Items.Add("Copiar enlace", null, delegate { if (ctxArticle != null) try { Clipboard.SetText(ctxArticle.L); } catch { } });
            itemMenu.Items.Add("Copiar título y enlace", null, delegate { if (ctxArticle != null) try { Clipboard.SetText(Tr.T(ctxArticle) +"\r\n" + ctxArticle.L); } catch { } });
            itemMenu.Items.Add("Marcar como no leída", null, delegate { if (ctxArticle != null) { read.Remove(ctxArticle.K); list.Invalidate(); } });

            trayMenu.Items.Add("Abrir Noticias Tech", null, delegate { ShowFromTray(); });
            trayMenu.Items.Add("Actualizar ahora", null, delegate { StartRefresh(); });
            trayMenu.Items.Add(new ToolStripSeparator());
            trayMenu.Items.Add("Salir", null, delegate { exiting = true; Close(); });
        }

        void SyncMenu()
        {
            miStart.Checked = GetAutoStart();
            miTray.Checked = cfg.KeepInTray;
            miTr.Checked = cfg.Translate;
            foreach (ToolStripMenuItem mi in miEvery) mi.Checked = (int)mi.Tag == cfg.RefreshMin;
        }

        static bool GetAutoStart()
        {
            try { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey)) return k != null && k.GetValue("NoticiasTech") != null; }
            catch { return false; }
        }

        void SetAutoStart(bool on)
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey, true))
                {
                    if (k == null) return;
                    if (on) k.SetValue("NoticiasTech", "\"" + Application.ExecutablePath + "\" /min");
                    else k.DeleteValue("NoticiasTech", false);
                }
                if (on && !cfg.KeepInTray) { cfg.KeepInTray = true; Store.SaveCfg(cfg); }
            }
            catch (Exception ex) { MessageBox.Show(this, "No se pudo cambiar el inicio con Windows:\r\n" + ex.Message, Text); }
        }

        void ShowSources()
        {
            using (SourcesForm f = new SourcesForm(sources, cfg))
            {
                f.ShowDialog(this);
                if (f.Changed) { Store.SaveCfg(cfg); StartRefresh(); }
            }
        }

        // Ventana para pegar la clave propia del traductor de Azure. La clave no sale de este equipo salvo hacia Azure.
        void ShowAzure()
        {
            using (Form f = new Form())
            {
                f.Text = "Traductor de Azure (clave propia)";
                f.FormBorderStyle = FormBorderStyle.FixedDialog; f.MaximizeBox = false; f.MinimizeBox = false; f.ShowInTaskbar = false;
                f.StartPosition = FormStartPosition.CenterParent;
                f.Font = SystemFonts.MessageBoxFont;
                f.AutoScaleDimensions = new SizeF(96F, 96F); f.AutoScaleMode = AutoScaleMode.Dpi;
                f.ClientSize = new Size(540, 330);

                Label info = new Label();
                info.Text = "Con una clave del recurso «Translator» de Azure (plan gratuito F0, 2 millones de caracteres al mes) la app traduce sin depender del servicio gratuito de Google.\r\n\r\n" +
                    "En portal.azure.com abre tu recurso Translator, entra en «Claves y punto de conexión» y copia aquí la CLAVE 1 y la Ubicación/Región. La clave se guarda cifrada solo en este equipo.";
                info.SetBounds(16, 14, 508, 110);
                Label l1 = new Label(); l1.Text = "Clave:"; l1.SetBounds(16, 134, 80, 20);
                TextBox key = new TextBox(); key.SetBounds(100, 131, 424, 24); key.UseSystemPasswordChar = true; key.Text = Az.Key;
                Label l2 = new Label(); l2.Text = "Región:"; l2.SetBounds(16, 168, 80, 20);
                TextBox reg = new TextBox(); reg.SetBounds(100, 165, 200, 24); reg.Text = Az.Region.Length > 0 ? Az.Region : "global";
                Label hint = new Label(); hint.Text = "por ejemplo: global, eastus, brazilsouth"; hint.ForeColor = SystemColors.GrayText; hint.SetBounds(308, 168, 220, 20);
                Label state = new Label(); state.SetBounds(16, 204, 508, 64);
                state.Text = Az.Key.Length == 0 ? "Sin clave: se usa el traductor gratuito de Google."
                    : "Clave guardada. Usado este mes: " + Az.Used().ToString("N0") + " de " + Az.MonthMax.ToString("N0") + " caracteres." + (Az.Bad ? "\r\nAzure rechazó esta clave la última vez." : "");
                Button ok = new Button(); ok.Text = "Probar y guardar"; ok.SetBounds(16, 284, 150, 30);
                Button del = new Button(); del.Text = "Quitar clave"; del.SetBounds(176, 284, 120, 30); del.Enabled = Az.Key.Length > 0;
                Button cancel = new Button(); cancel.Text = "Cerrar"; cancel.SetBounds(424, 284, 100, 30); cancel.DialogResult = DialogResult.Cancel;
                f.Controls.AddRange(new Control[] { info, l1, key, l2, reg, hint, state, ok, del, cancel });
                f.AcceptButton = ok; f.CancelButton = cancel;

                ok.Click += delegate
                {
                    string k = key.Text.Trim(), r = reg.Text.Trim();
                    if (k.Length == 0) { state.Text = "Pega primero la clave."; return; }
                    f.Cursor = Cursors.WaitCursor; state.Text = "Probando la clave con Azure…"; state.Refresh();
                    try
                    {
                        List<string> probe = new List<string>(); probe.Add("Hello, world");
                        string[] res = Az.Call(probe, k, r);
                        cfg.AzKey = Az.Protect(k); cfg.AzRegion = r; Store.SaveCfg(cfg);
                        Az.Key = k; Az.Region = r; Az.Bad = false; Az.PausedUntil = 0;
                        f.Cursor = Cursors.Default;
                        MessageBox.Show(f, "La clave funciona (prueba: «" + res[0] + "»).\r\nDesde ahora las noticias se traducen con Azure.", "Traductor de Azure", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        f.DialogResult = DialogResult.OK;
                    }
                    catch (Exception ex)
                    {
                        f.Cursor = Cursors.Default;
                        WebException we = ex as WebException;
                        HttpWebResponse hr = we == null ? null : we.Response as HttpWebResponse;
                        string why = hr == null ? null : Az.Explain((int)hr.StatusCode);
                        state.Text = "No se guardó. " + (why ?? Net.Explain(ex)) + (hr != null ? " (HTTP " + (int)hr.StatusCode + ")" : "");
                    }
                };
                del.Click += delegate
                {
                    cfg.AzKey = ""; cfg.AzRegion = ""; Store.SaveCfg(cfg);
                    Az.Key = ""; Az.Region = ""; Az.Bad = false;
                    f.DialogResult = DialogResult.Abort;
                };

                DialogResult dr = f.ShowDialog(this);
                if (dr == DialogResult.OK) { lastTrEnd = DateTime.MinValue; StartTranslate(); }
            }
        }

        // --- ventana / bandeja
        protected override void SetVisibleCore(bool value)
        {
            if (startHidden) { value = false; if (!IsHandleCreated) CreateHandle(); }
            base.SetVisibleCore(value);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            UI.DarkTitle(this);
            BeginInvoke((MethodInvoker)delegate { StartRefresh(); });
        }

        public void ShowFromTray()
        {
            startHidden = false;
            Show();
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Activate();
            Rebuild(true);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!exiting && cfg.KeepInTray && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
                newSince = DateTime.UtcNow.Ticks;
                SaveAll();
                // Ventana oculta: buen momento para instalar la version nueva y volver a la bandeja
                if (Updater.ReadyVer != null) Ui(delegate { ApplyUpdate(true); });
                return;
            }
            tray.Visible = false;
            cfg.LastClosed = DateTime.UtcNow.Ticks;
            SaveAll();
            Updater.Apply(false, false);   // si habia una version descargada, queda instalada para la proxima vez
            base.OnFormClosing(e);
        }

        void SaveAll()
        {
            HashSet<string> alive = new HashSet<string>(store.Snapshot().Select(a => a.K));
            read.RemoveWhere(k => !alive.Contains(k));
            cfg.Read = read.ToList();
            Store.SaveCfg(cfg);
            store.Save();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.F5) { StartRefresh(); e.Handled = true; }
            else if (e.Control && e.KeyCode == Keys.F) { search.Box.Focus(); search.Box.SelectAll(); e.Handled = true; e.SuppressKeyPress = true; }
            else if (e.KeyCode == Keys.Escape && search.Box.Focused) { search.Box.Text = ""; list.Focus(); e.Handled = true; e.SuppressKeyPress = true; }
            base.OnKeyDown(e);
        }

        // --- datos
        void OpenArticle(Article a)
        {
            if (!Net.IsHttp(a.L)) return;
            read.Add(a.K);
            try { Process.Start(new ProcessStartInfo(a.L) { UseShellExecute = true }); }
            catch (Exception ex) { MessageBox.Show(this, "No se pudo abrir el navegador:\r\n" + ex.Message, Text); }
        }

        static string DayName(DateTime local)
        {
            DateTime today = DateTime.Now.Date;
            if (local.Date == today) return "Hoy";
            if (local.Date == today.AddDays(-1)) return "Ayer";
            string s = local.ToString("dddd d 'de' MMMM", new CultureInfo("es-ES"));
            return char.ToUpper(s[0]) + s.Substring(1);
        }

        void Rebuild(bool keepScroll)
        {
            List<Article> all = store.Snapshot();
            Dictionary<string, int> counts = new Dictionary<string, int>();
            foreach (NavItem n in nav) counts[n.Text] = 0;
            List<Article> show = new List<Article>();
            foreach (Article a in all)
            {
                if (query.Length > 0)
                {
                    if (a.N == null) a.N = Txt.Norm(a.T + " " + a.S + " " + a.Src + " " + a.TE + " " + a.SE);
                    bool ok = true;
                    foreach (string w in query.Split(' ')) if (w.Length > 0 && a.N.IndexOf(w, StringComparison.Ordinal) < 0) { ok = false; break; }
                    if (!ok) continue;
                }
                bool isNew = a.F > newSince && !read.Contains(a.K);
                counts["Todas"]++;
                if (isNew) counts["Nuevas"]++;
                if (counts.ContainsKey(a.C)) counts[a.C]++; else counts[Cats.Gen]++;
                if (cat == "Todas" || (cat == "Nuevas" && isNew) || a.C == cat) show.Add(a);
            }
            show.Sort(delegate(Article x, Article y) { int c = y.D.CompareTo(x.D); return c != 0 ? c : string.CompareOrdinal(x.K, y.K); });

            List<Row> rows = new List<Row>(show.Count + 8);
            string lastDay = null;
            foreach (Article a in show)
            {
                string day = DayName(new DateTime(a.D, DateTimeKind.Utc).ToLocalTime());
                if (day != lastDay) { rows.Add(new Row { Header = day }); lastDay = day; }
                rows.Add(new Row { A = a });
            }
            // cantidad por dia en el encabezado
            for (int i = 0; i < rows.Count; i++)
            {
                if (rows[i].A != null) continue;
                int n = 0;
                for (int j = i + 1; j < rows.Count && rows[j].A != null; j++) n++;
                rows[i].Header += "   ·   " + n + (n == 1 ? " noticia" : " noticias");
            }
            foreach (NavItem n in nav) { n.CountText = counts[n.Text].ToString("#,0", new CultureInfo("es-ES")); n.Invalidate(); }
            list.EmptyText = refreshing && all.Count == 0 ? "Consultando las fuentes por primera vez…"
                : query.Length > 0 ? "No hay noticias que coincidan con la búsqueda."
                : cat == "Nuevas" ? "No hay noticias nuevas desde la última vez."
                : all.Count == 0 ? "Sin noticias todavía. Revise la conexión a internet y pulse Actualizar."
                : "No hay noticias en este filtro.";
            shown = show;
            list.SetRows(rows, keepScroll);
        }

        void UpdateStatus(string progress)
        {
            if (progress != null) { status.Text = progress; return; }
            if (refreshing) return;
            string s;
            if (lastRefresh == DateTime.MinValue)
                s = store.Count > 0 ? "Mostrando las noticias guardadas" : "Sin actualizar todavía";
            else
                s = "Actualizado " + Txt.Ago(lastRefresh) + " (" + lastRefresh.ToLocalTime().ToString("HH:mm") + ")";
            if (okSources >= 0) s += "   ·   respondieron " + okSources + " de " + sources.Count(x => x.Enabled) + " fuentes";
            s += "   ·   " + store.Count.ToString("#,0", new CultureInfo("es-ES")) + " noticias de los últimos " + Store.KeepDays + " días";
            s += "   ·   se actualiza cada " + (cfg.RefreshMin >= 60 ? (cfg.RefreshMin / 60) + " h" : cfg.RefreshMin + " min");
            if (trNote.Length > 0) s += "   ·   " + trNote;
            if (Updater.ReadyVer != null) s = "Versión " + Updater.ReadyVer + " lista: se instala al cerrar u ocultar la ventana   ·   " + s;
            status.Text = s;
        }

        // --- actualizacion automatica de la app
        DateTime lastUpdCheck = DateTime.UtcNow.AddHours(-3).AddSeconds(20);   // primera busqueda poco despues de abrir

        void StartUpdateCheck(bool manual)
        {
            lastUpdCheck = DateTime.UtcNow;
            Thread t = new Thread(delegate()
            {
                string msg = Updater.Check();
                Ui(delegate
                {
                    if (Updater.ReadyVer != null)
                    {
                        if (!Visible) { ApplyUpdate(true); return; }
                        if (manual && MessageBox.Show(this, "Se descargó la versión " + Updater.ReadyVer + " de Noticias Tech.\r\n\r\n¿Reiniciar la app ahora para instalarla?\r\nSi elige No, se instalará sola al cerrar u ocultar la ventana.",
                                "Actualización", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes) { ApplyUpdate(false); return; }
                    }
                    else if (manual) MessageBox.Show(this, msg, "Actualización", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    UpdateStatus(null);
                });
            });
            t.IsBackground = true;
            t.Start();
        }

        void ApplyUpdate(bool minimized)
        {
            if (Updater.Apply(true, minimized)) { exiting = true; Close(); }
        }

        void Ui(MethodInvoker a)
        {
            try { if (IsHandleCreated && !IsDisposed) BeginInvoke(a); } catch { }
        }

        public void StartRefresh()
        {
            if (refreshing) return;
            List<Source> act = sources.Where(s => s.Enabled).ToList();
            if (act.Count == 0) { UpdateStatus("No hay fuentes activas. Active alguna en Opciones > Fuentes de noticias."); return; }
            refreshing = true;
            lastTry = DateTime.UtcNow;
            btnRefresh.Enabled = false; btnRefresh.Text = "Actualizando…";
            UpdateStatus("Consultando " + act.Count + " fuentes…");
            if (store.Count == 0) Rebuild(false);
            bool firstRun = cfg.LastClosed == 0 && newSince == long.MaxValue;

            Thread t = new Thread(delegate()
            {
                int done = 0, ok = 0, added = 0;
                List<Article> fresh = new List<Article>();
                object lk = new object();
                DateTime lastPaint = DateTime.UtcNow;
                Feed.FetchAll(act, delegate(Source s, List<Article> items)
                {
                    bool repaint = false; int d, o;
                    lock (lk)
                    {
                        done++;
                        if (items != null) { ok++; added += store.Merge(items, fresh); }
                        d = done; o = ok;
                        if ((DateTime.UtcNow - lastPaint).TotalMilliseconds > 900) { lastPaint = DateTime.UtcNow; repaint = true; }
                    }
                    Ui(delegate
                    {
                        UpdateStatus("Consultando fuentes… " + d + " de " + act.Count + "   ·   " + s.Name);
                        if (repaint && Visible) Rebuild(true);
                    });
                });
                store.Prune();
                store.Save();
                int total = added, okFinal = ok;
                Ui(delegate
                {
                    refreshing = false;
                    okSources = okFinal;
                    if (okFinal > 0) lastRefresh = DateTime.UtcNow;
                    if (firstRun && okFinal > 0) newSince = DateTime.UtcNow.Ticks;
                    btnRefresh.Enabled = true; btnRefresh.Text = "Actualizar";
                    Rebuild(true);
                    UpdateStatus(okFinal == 0 ? "No respondió ninguna fuente. Revise la conexión a internet." : null);
                    if (okFinal > 0) StartTranslate();
                    if (!Visible && total > 0 && !firstRun && fresh.Count > 0)
                    {
                        Article topA = fresh.OrderByDescending(x => x.D).First();
                        try { tray.ShowBalloonTip(8000, total == 1 ? "1 noticia nueva" : total + " noticias nuevas", Tr.T(topA) + "\r\n— " + topA.Src, ToolTipIcon.None); } catch { }
                    }
                });
            });
            t.IsBackground = true;
            t.Start();
        }
    }

    // ------------------------------------------------------------------ entrada
    static class Program
    {
        // Diagnostico: NoticiasTech.exe /probar-fuentes informe.txt
        static void Probe(string outFile)
        {
            List<Source> srcs = Sources.Default();
            srcs.AddRange(Sources.LoadExtra());
            Dictionary<Source, List<Article>> res = new Dictionary<Source, List<Article>>();
            Stopwatch sw = Stopwatch.StartNew();
            Feed.FetchAll(srcs, delegate(Source s, List<Article> items) { lock (res) res[s] = items; });
            StringBuilder sb = new StringBuilder();
            int ok = 0, total = 0;
            Dictionary<string, int> perCat = new Dictionary<string, int>();
            foreach (Source s in srcs)
            {
                List<Article> items = res.ContainsKey(s) ? res[s] : null;
                if (items != null && items.Count > 0) ok++;
                int n = items == null ? 0 : items.Count;
                total += n;
                int img = items == null ? 0 : items.Count(a => !string.IsNullOrEmpty(a.I));
                string newest = n == 0 ? "-" : new DateTime(items.Max(a => a.D), DateTimeKind.Utc).ToLocalTime().ToString("dd/MM HH:mm");
                sb.AppendLine(string.Format("{0,-4}| {1,-28}| {2,3} noticias | img {3,3} | {4} | {5}", n > 0 ? "OK" : "FALLA", s.Name, n, img, newest, s.Status));
                if (items != null)
                {
                    foreach (Article a in items) { int c; perCat.TryGetValue(a.C, out c); perCat[a.C] = c + 1; }
                    foreach (Article a in items.Take(2)) sb.AppendLine("       [" + a.C + "] " + a.T);
                }
            }
            sb.AppendLine();
            sb.AppendLine("Fuentes con noticias: " + ok + " de " + srcs.Count + " · noticias: " + total + " · " + sw.Elapsed.TotalSeconds.ToString("0.0") + " s");
            foreach (KeyValuePair<string, int> kv in perCat.OrderByDescending(k => k.Value)) sb.AppendLine("  " + kv.Key + ": " + kv.Value);
            File.WriteAllText(outFile, sb.ToString(), new UTF8Encoding(false));
        }

        // Diagnostico: NoticiasTech.exe /probar-traductor informe.txt
        // Hace una pasada del traductor sobre las noticias guardadas y deja como termino (tambien queda en traductor.log).
        static void ProbeTr(string outFile)
        {
            Store st = new Store();
            st.Load();
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Antes: faltan " + Tr.Left(st));
            DateTime t0 = DateTime.UtcNow;
            int ticks = 0;
            Tr.RunNow(st, delegate { ticks++; if (ticks >= 20) Tr.On = false; });   // 20 lotes bastan para medir
            Tr.On = true;
            st.Save();
            sb.AppendLine("Despues: faltan " + Tr.Left(st));
            sb.AppendLine("Lotes correctos: " + ticks + " en " + (int)(DateTime.UtcNow - t0).TotalSeconds + " s");
            sb.AppendLine("Motivo de parada: " + (Tr.Note ?? "ninguno (termino)"));
            Article ej = st.Snapshot().Where(a => a.Lg == "en" && !string.IsNullOrEmpty(a.SE)).OrderByDescending(a => a.D).FirstOrDefault();
            if (ej != null) { sb.AppendLine("Ejemplo: " + ej.TE); sb.AppendLine("         " + ej.SE); }
            File.WriteAllText(outFile, sb.ToString(), new UTF8Encoding(false));
        }

        // Diagnostico: NoticiasTech.exe /probar-imagenes informe.txt
        // Toma noticias guardadas sin imagen y comprueba si su pagina declara una; y decodifica algunas WebP.
        static void ProbeImages(string outFile)
        {
            Store st = new Store();
            st.Load();
            List<Article> all = st.Snapshot();
            StringBuilder sb = new StringBuilder();
            int ok = 0, n = 0;
            foreach (IGrouping<string, Article> g in all.Where(a => string.IsNullOrEmpty(a.I)).GroupBy(a => a.Src).OrderByDescending(x => x.Count()).Take(30))
            {
                Article a = g.First();
                string r; n++;
                try { r = PageImg.Find(a.L); if (r != null) ok++; else r = "(la pagina no declara imagen)"; }
                catch (Exception ex) { r = "ERROR " + Net.Explain(ex); }
                sb.AppendLine(string.Format("{0,-30} {1,3} sin imagen | {2}", g.Key, g.Count(), r.Length > 110 ? r.Substring(0, 110) : r));
            }
            sb.AppendLine("Paginas con imagen: " + ok + " de " + n + " fuentes probadas");
            sb.AppendLine();
            int wok = 0, wn = 0;
            foreach (Article a in all.Where(x => !string.IsNullOrEmpty(x.I) && x.I.IndexOf(".webp", StringComparison.OrdinalIgnoreCase) >= 0).GroupBy(x => x.Src).Select(x => x.First()).Take(8))
            {
                wn++;
                string r;
                try
                {
                    byte[] d = Net.Download(a.I, 6 * 1024 * 1024, 12000, "image/webp,image/*;q=0.8,*/*;q=0.5");
                    using (Bitmap b = Thumbs.Wic(d)) { r = b == null ? "no se pudo leer" : b.Width + "x" + b.Height; if (b != null) wok++; }
                }
                catch (Exception ex) { r = "ERROR " + ex.GetType().Name + ": " + ex.Message; }
                sb.AppendLine(string.Format("WebP {0,-26} {1}", a.Src, r));
            }
            sb.AppendLine("WebP leidas: " + wok + " de " + wn);
            File.WriteAllText(outFile, sb.ToString(), new UTF8Encoding(false));
        }

        // Desinstalacion (la registra el instalador):  NoticiasTech.exe /desinstalar [/silencioso]
        // Solo actua si esta copia es la instalada; en modo silencioso nunca borra noticias ni ajustes.
        static int Uninstall(bool silent)
        {
            const string unKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\NoticiasTech";
            const string title = "Desinstalar Noticias Tech";
            string exe = Application.ExecutablePath, dir = Path.GetDirectoryName(exe), reg = null;
            try { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(unKey)) if (k != null) reg = k.GetValue("InstallLocation") as string; } catch { }
            if (reg == null || !string.Equals(reg.TrimEnd('\\'), dir.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
            {
                if (!silent) MessageBox.Show("Esta copia de Noticias Tech no se instaló con el instalador, así que no hay nada que desinstalar.\r\nPara quitarla basta con borrar el archivo:\r\n" + exe, title, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return 1;
            }
            string data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NoticiasTech");
            bool delData = false;
            if (!silent)
            {
                if (MessageBox.Show("Se quitará Noticias Tech de este equipo:\r\n\r\n  •  el programa (" + dir + ")\r\n  •  los accesos directos del escritorio y del menú Inicio\r\n  •  el inicio con Windows\r\n\r\n¿Continuar?",
                        title, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return 2;
                if (Directory.Exists(data))
                {
                    long bytes = 0; int files = 0;
                    try { foreach (string f in Directory.GetFiles(data, "*", SearchOption.AllDirectories)) { bytes += new FileInfo(f).Length; files++; } } catch { }
                    delData = MessageBox.Show("¿Borrar también las noticias guardadas y los ajustes?\r\n\r\n" + data + "\r\n" + files + " archivos, " + (bytes / 1048576.0).ToString("0.0") + " MB. No se puede deshacer.\r\n\r\nElija No si piensa volver a instalar la app.",
                        title, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
                }
            }
            int me = Process.GetCurrentProcess().Id;
            foreach (Process p in Process.GetProcessesByName("NoticiasTech"))
            {
                try
                {
                    if (p.Id == me || !string.Equals(p.MainModule.FileName, exe, StringComparison.OrdinalIgnoreCase)) continue;
                    p.CloseMainWindow();
                    if (!p.WaitForExit(2500)) { p.Kill(); p.WaitForExit(3000); }
                }
                catch { }
            }
            foreach (Environment.SpecialFolder sf in new Environment.SpecialFolder[] { Environment.SpecialFolder.Programs, Environment.SpecialFolder.DesktopDirectory })
                try { File.Delete(Path.Combine(Environment.GetFolderPath(sf), "Noticias Tech.lnk")); } catch { }
            try { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true)) if (k != null) k.DeleteValue("NoticiasTech", false); } catch { }
            try { Registry.CurrentUser.DeleteSubKeyTree(unKey, false); } catch { }
            if (delData) try { Directory.Delete(data, true); } catch { }
            // El .exe no puede borrarse a si mismo mientras corre: lo hace cmd un instante despues.
            // rmdir sin /s solo quita la carpeta si quedo vacia.
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo("cmd.exe", "/c ping 127.0.0.1 -n 3 >nul & del /f /q \"" + exe + "\" & rmdir \"" + dir + "\"");
                psi.CreateNoWindow = true; psi.UseShellExecute = false; psi.WorkingDirectory = Path.GetTempPath();
                Process.Start(psi);
            }
            catch { }
            if (!silent) MessageBox.Show("Noticias Tech se desinstaló de este equipo.", title, MessageBoxButtons.OK, MessageBoxIcon.Information);
            return 0;
        }

        [STAThread]
        static int Main(string[] args)
        {
            Net.Init();
            bool min = false;
            if (args.Any(x => x.ToLowerInvariant() == "/desinstalar"))
                return Uninstall(args.Any(x => x.ToLowerInvariant() == "/silencioso"));
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i].ToLowerInvariant();
                if (a == "/min") min = true;
                else if (a == "/icono" && i + 1 < args.Length) { UI.WriteIco(args[i + 1]); return 0; }
                else if (a == "/probar-fuentes" && i + 1 < args.Length) { Probe(args[i + 1]); return 0; }
                else if (a == "/probar-imagenes" && i + 1 < args.Length) { ProbeImages(args[i + 1]); return 0; }
                else if (a == "/probar-traductor" && i + 1 < args.Length) { ProbeTr(args[i + 1]); return 0; }
            }

            bool created;
            // con carpeta de datos de prueba no cuenta como la misma app: no molesta a la que el usuario tiene abierta
            string evName = "NoticiasTech_Mostrar_v1" + (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("NOTICIASTECH_DATOS")) ? "" : "_prueba");
            using (EventWaitHandle ev = new EventWaitHandle(false, EventResetMode.AutoReset, evName, out created))
            {
                if (!created) { ev.Set(); return 0; }   // ya esta abierta: traerla al frente

                Updater.CleanUp();
                Updater.SyncInstalledVersion();
                try { UI.SetProcessDPIAware(); } catch { }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) UI.S = g.DpiX / 96f;
                UI.InitFonts();

                MainForm f = new MainForm(min);
                Thread waiter = new Thread(delegate()
                {
                    while (true)
                    {
                        ev.WaitOne();
                        try { if (f.IsDisposed) return; f.BeginInvoke((MethodInvoker)delegate { f.ShowFromTray(); }); } catch { return; }
                    }
                });
                waiter.IsBackground = true;
                waiter.Start();
                Application.Run(f);
            }
            return 0;
        }
    }
}
