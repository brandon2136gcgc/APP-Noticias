package io.github.brandon2136gcgc.noticiastech

import java.io.ByteArrayOutputStream
import java.io.IOException
import java.net.HttpURLConnection
import java.net.SocketTimeoutException
import java.net.URL
import java.net.UnknownHostException
import java.text.Normalizer
import java.text.SimpleDateFormat
import java.util.Locale
import java.util.TimeZone

// ---------------------------------------------------------------- modelo
object Cats {
    const val IA = "IA"
    const val CEL = "Celulares"
    const val HW = "Hardware PC"
    const val SW = "Software"
    const val JUEGOS = "Videojuegos"
    const val GRATIS = "Juegos gratis"
    const val SEG = "Seguridad"
    const val OFICIAL = "Oficial"
    const val GEN = "General"
    const val TV = "TV y audio"
    const val TODAS = "Todas"
    const val NUEVAS = "Nuevas"
    val ALL: List<String> = listOf(GRATIS, JUEGOS, CEL, IA, TV, HW, SW, SEG, OFICIAL, GEN)   // orden en que se muestran las secciones

    fun color(c: String): Int = when (c) {
        IA -> 0xFFB48CFF.toInt()
        CEL -> 0xFF4DD4A8.toInt()
        HW -> 0xFFFFA94D.toInt()
        TV -> 0xFFE599F7.toInt()
        SW -> 0xFF4DA3FF.toInt()
        JUEGOS -> 0xFFFF6FA5.toInt()
        GRATIS -> 0xFF8CE04A.toInt()
        SEG -> 0xFFFF6B6B.toInt()
        OFICIAL -> 0xFF5FD8E8.toInt()
        NUEVAS -> 0xFFFFD43B.toInt()
        TODAS -> 0xFFE9EDF2.toInt()
        else -> 0xFF9AA7B8.toInt()
    }
}

object Col {
    const val BG = 0xFF0E1116.toInt()
    const val SIDE = 0xFF12161C.toInt()
    const val CARD = 0xFF181D25.toInt()
    const val CARD_SEL = 0xFF263348.toInt()
    const val LINE = 0xFF2A313C.toInt()
    const val TEXT = 0xFFE9EDF2.toInt()
    const val DIM = 0xFF97A1AF.toInt()
    const val FAINT = 0xFF6B7584.toInt()
    const val ACCENT = 0xFF4DA3FF.toInt()
}

class Source(val name: String, val url: String, val cat: String, val lang: String, val kind: String? = null) {
    @Volatile var enabled: Boolean = true
    @Volatile var status: String = "Sin consultar"
    @Volatile var count: Int = -1
}

class Article {
    var k: String = ""      // clave (enlace normalizado)
    var t: String = ""      // titulo
    var l: String = ""      // enlace
    var s: String = ""      // resumen
    var src: String = ""    // fuente
    var c: String = ""      // categoria
    var lg: String = ""     // idioma de la fuente: es / en
    var i: String? = null   // imagen
    var d: Long = 0L        // fecha de publicacion (ms)
    var f: Long = 0L        // primera vez vista (ms)
    var te: String? = null  // titulo traducido
    var se: String? = null  // resumen traducido
    @Volatile var n: String? = null // texto normalizado para buscar
}

// ---------------------------------------------------------------- texto
object Txt {
    private val reMarks = Regex("\\p{Mn}+")
    private val reScript = Regex("<(script|style)\\b[^>]*>.*?</\\1>", setOf(RegexOption.DOT_MATCHES_ALL, RegexOption.IGNORE_CASE))
    private val reTags = Regex("<[^>]*>")
    private val reWs = Regex("\\s+")
    private val reTail = Regex(
        "(The post .{0,200} appeared first on .*|La entrada .{0,200} se public. primero en .*|Continue reading.*|Read more\\W*|\\[\\s*…\\s*\\]|\\[\\s*\\.\\.\\.\\s*\\])\\z",
        RegexOption.IGNORE_CASE
    )
    private val reEntity = Regex("&(#[xX][0-9a-fA-F]{1,6}|#[0-9]{1,7}|[a-zA-Z][a-zA-Z0-9]{1,10});")
    private val entities: Map<String, String> = mapOf(
        "amp" to "&", "lt" to "<", "gt" to ">", "quot" to "\"", "apos" to "'", "nbsp" to " ",
        "aacute" to "á", "eacute" to "é", "iacute" to "í", "oacute" to "ó", "uacute" to "ú", "ntilde" to "ñ", "uuml" to "ü",
        "Aacute" to "Á", "Eacute" to "É", "Iacute" to "Í", "Oacute" to "Ó", "Uacute" to "Ú", "Ntilde" to "Ñ", "Uuml" to "Ü",
        "iquest" to "¿", "iexcl" to "¡", "laquo" to "«", "raquo" to "»", "hellip" to "…", "mdash" to "—", "ndash" to "–",
        "rsquo" to "’", "lsquo" to "‘", "ldquo" to "“", "rdquo" to "”", "euro" to "€", "copy" to "©", "reg" to "®",
        "trade" to "™", "deg" to "°", "middot" to "·", "bull" to "•", "ordm" to "º", "ordf" to "ª", "ccedil" to "ç",
        "agrave" to "à", "egrave" to "è", "atilde" to "ã", "otilde" to "õ", "ecirc" to "ê", "ocirc" to "ô", "acirc" to "â"
    )

    fun norm(s: String?): String {
        if (s.isNullOrEmpty()) return ""
        return reMarks.replace(Normalizer.normalize(s.lowercase(Locale.ROOT), Normalizer.Form.NFD), "")
    }

    fun decode(s: String): String {
        if (s.indexOf('&') < 0) return s
        return reEntity.replace(s) { m ->
            val e = m.groupValues[1]
            try {
                if (e[0] == '#') {
                    val code = if (e[1] == 'x' || e[1] == 'X') e.substring(2).toInt(16) else e.substring(1).toInt()
                    if (code in 1..0x10FFFF) String(Character.toChars(code)) else " "
                } else entities[e] ?: m.value
            } catch (ex: Exception) {
                m.value
            }
        }
    }

    fun clean(html: String?, max: Int): String {
        if (html.isNullOrEmpty()) return ""
        var s: String = html
        if (s.contains("&lt;")) s = decode(s)
        s = reScript.replace(s, " ")
        s = reTags.replace(s, " ")
        s = decode(s)
        s = s.replace(' ', ' ')
        s = reWs.replace(s, " ").trim()
        s = reTail.replace(s, "").trim()
        if (max > 0 && s.length > max) {
            var cut = s.lastIndexOf(' ', max)
            if (cut < max / 2) cut = max
            s = s.substring(0, cut).trimEnd(' ', ',', ';', ':', '-') + "…"
        }
        return s
    }

    fun ago(ms: Long): String {
        val min = (System.currentTimeMillis() - ms) / 60000L
        if (min < 1) return "ahora"
        if (min < 60) return "hace $min min"
        if (min < 1440) return "hace ${min / 60} h"
        val d = min / 1440
        return if (d == 1L) "hace 1 día" else "hace $d días"
    }

    private val datePatterns = arrayOf(
        "EEE, d MMM yyyy HH:mm:ss Z", "EEE, d MMM yyyy HH:mm:ss zzz", "d MMM yyyy HH:mm:ss Z", "d MMM yyyy HH:mm:ss zzz",
        "EEE, d MMM yyyy HH:mm Z", "yyyy-MM-dd'T'HH:mm:ssXXX", "yyyy-MM-dd'T'HH:mm:ss.SSSXXX", "yyyy-MM-dd'T'HH:mm:ssZ",
        "yyyy-MM-dd'T'HH:mmXXX", "yyyy-MM-dd'T'HH:mm:ss", "yyyy-MM-dd HH:mm:ss", "yyyy-MM-dd"
    )
    private val dateFormats: List<SimpleDateFormat> by lazy {
        datePatterns.map { p ->
            SimpleDateFormat(p, Locale.US).apply { timeZone = TimeZone.getTimeZone("UTC"); isLenient = true }
        }
    }
    private val reFrac = Regex("(\\.\\d{3})\\d+")

    /** Fecha de un RSS/Atom en milisegundos, o null si no se entiende. */
    fun date(raw: String?): Long? {
        if (raw.isNullOrBlank()) return null
        var s = reWs.replace(raw.trim(), " ")
        s = reFrac.replace(s, "$1")
        if (s.endsWith("Z") && s.contains('T')) s = s.substring(0, s.length - 1) + "+00:00"
        synchronized(dateFormats) {
            for (f in dateFormats) {
                try {
                    val d = f.parse(s)
                    if (d != null) return d.time
                } catch (e: Exception) {
                    // probar el siguiente formato
                }
            }
        }
        return null
    }

    fun key(link: String): String {
        var k = link.trim()
        val h = k.indexOf('#')
        if (h >= 0) k = k.substring(0, h)
        val q = k.indexOf('?')
        if (q >= 0 && k.indexOf("utm_", q, ignoreCase = true) >= 0) k = k.substring(0, q)
        k = k.lowercase(Locale.ROOT)
        if (k.startsWith("https://")) k = k.substring(8) else if (k.startsWith("http://")) k = k.substring(7)
        if (k.startsWith("www.")) k = k.substring(4)
        return k.trimEnd('/')
    }
}

// ---------------------------------------------------------------- clasificador por palabras clave
object Classifier {
    private fun r(words: String) = Regex("(?<![a-z0-9])(?:$words)(?![a-z0-9])")

    private val cats = arrayOf(Cats.IA, Cats.CEL, Cats.HW, Cats.JUEGOS, Cats.TV, Cats.SEG, Cats.SW)
    private val rx = arrayOf(
        r("""ia|ai|a\.i\.|inteligencia artificial|artificial intelligence|chatgpt|openai|gpt-?\d[\w.]*|gpt|gemini|claude|anthropic|copilot|llms?|machine learning|deep learning|aprendizaje automatico|deepmind|midjourney|stable diffusion|grok|xai|deepseek|chatbots?|agentes? de ia|ai agents?|agentic|generativa|generative|redes? neuronal(?:es)?|neural networks?|perplexity|hugging face|agi|superinteligencia|superintelligence|modelos? de lenguaje|language models?|notebooklm|sora"""),
        r("""iphone|iphones|android|smartphones?|celular(?:es)?|movil(?:es)?|telefonos?|phones?|galaxy|pixel|xiaomi|redmi|oneplus|oppo|realme|huawei|motorola|nothing phone|snapdragon|mediatek|dimensity|exynos|ios \d+|one ui|hyperos|plegables?|foldables?|tablets?|ipad|smartwatch(?:es)?|apple watch|galaxy watch|5g|esim"""),
        r("""gpus?|cpus?|rtx|gtx|geforce|radeon|ryzen|intel|amd|nvidia|core ultra|tarjetas? graficas?|graphics cards?|procesador(?:es)?|processors?|placas? base|motherboards?|ssd|nvme|ddr[45]|ram|monitor(?:es)?|monitors|portatil(?:es)?|laptops?|pc|pcs|mini pc|fuente de alimentacion|psu|refrigeracion liquida|disipador|chipset|threadripper|epyc|xeon|tsmc|chips?|semiconductor(?:es)?|semiconductors|overclock(?:ing)?|benchmarks?|teclados?|keyboards?|perifericos|arrow lake|panther lake|nova lake|zen \d|am5|lga ?\d+|vram|hdd|disco duro"""),
        r("""videojuegos?|juegos?|games?|gaming|playstation|ps[456]|xbox|nintendo|switch 2|nintendo switch|steam|steam deck|epic games|gta|gta 6|zelda|mario|fortnite|minecraft|call of duty|esports|game pass|dlc|rpg|shooter|trailer|gameplay"""),
        r("""oled|qled|qd-oled|mini-?led|micro-?led|televisor(?:es)?|television(?:es)?|smart tvs?|tvs?|teles?|soundbars?|barras? de sonido|parlantes?|altavoz|altavoces|speakers?|auriculares|audifonos|headphones?|earbuds|airpods|jbl|bose|sonos|sennheiser|harman kardon|marshall|dolby atmos|dolby vision|hdr10|subwoofers?|home cinema|home theater|cine en casa|proyector(?:es)?|projectors?|bravia|hisense|tcl|tocadiscos|turntables?|hi-fi|hifi|amplificador(?:es)?|av receivers?|8k|webos|tizen|google tv|roku|fire tv|chromecast|cancelacion de ruido|noise cancell?ing"""),
        r("""ciberseguridad|cybersecurity|malware|ransomware|phishing|vulnerabilidad(?:es)?|vulnerabilit(?:y|ies)|hackers?|hackeo|hackean|hacked|hacking|brecha|breach(?:es)?|zero-day|0-day|exploits?|cve-\d+-\d+|ciberataques?|cyberattacks?|estafas?|scams?|spyware|botnet|contrasenas?|passwords?|filtracion de datos|troyanos?|trojan|backdoor|patch tuesday|ciberdelincuentes|fraude|ddos"""),
        r("""windows|windows 1[01]|linux|ubuntu|debian|fedora|macos|chrome|firefox|edge|navegador(?:es)?|browsers?|apps?|aplicacion(?:es)?|whatsapp|telegram|instagram|tiktok|youtube|spotify|netflix|office|excel|kernel|open source|codigo abierto|software|drivers?|github|python|rust|javascript|programacion|developers?|desarrolladores|gnome|kde|wine|android studio|visual studio|vs code""")
    )
    private val rxGratis = r("""juegos? (?:de pc |de steam |completos? )?gratis|juegos? gratuitos?|juegazos? gratis|gratis (?:en|para|por) (?:steam|epic|epic games|epic games store|gog|prime gaming|playstation|ps plus|xbox|pc)|(?:steam|epic|epic games|epic games store|gog|prime gaming) (?:regala|regalan|regalara)|regala(?:n)? (?:un |dos |tres |este |estos |\d+ )?juegos?|free (?:[a-z0-9]+ ){0,3}games?|free to keep|free (?:on|at) (?:steam|epic|epic games|the epic games store|gog|prime gaming)|giveaways?|free weekend|fin de semana gratis|gratis para siempre|gratis y para siempre""")

    private fun hits(re: Regex, s: String): Int {
        if (s.isEmpty()) return 0
        var n = 0
        for (m in re.findAll(s)) {
            n++
            if (n >= 3) break
        }
        return n
    }

    fun classify(title: String, summary: String, srcCat: String): String {
        val t = Txt.norm(title)
        val s = Txt.norm(summary)
        if (srcCat == Cats.OFICIAL) return Cats.OFICIAL   // comunicados del propio fabricante
        if (srcCat == Cats.GRATIS || rxGratis.containsMatchIn(t)) return Cats.GRATIS
        var best = srcCat
        var bestScore = if (srcCat == Cats.GEN) 2 else 4
        for (i in cats.indices) {
            var sc = hits(rx[i], t) * 3 + hits(rx[i], s)
            if (cats[i] == srcCat) sc += 4
            if (sc > bestScore) {
                bestScore = sc
                best = cats[i]
            }
        }
        return best
    }
}

// ---------------------------------------------------------------- red
class HttpError(val code: Int) : IOException("Error HTTP $code")

object Net {
    // Sin "Mobile": con identificador de navegador movil algunas fuentes (GSMArena) redirigen el RSS a su web movil en bucle
    const val UA = "Mozilla/5.0 (X11; Linux x86_64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36 NoticiasTech/1.11"

    fun isHttp(u: String?): Boolean =
        u != null && (u.startsWith("http://", ignoreCase = true) || u.startsWith("https://", ignoreCase = true))

    /** Respuesta de una descarga condicional: data == null significa "sin cambios desde la ultima vez" (HTTP 304). */
    class Resp(val data: ByteArray?, val etag: String?, val lastMod: String?)

    fun get(url: String, maxBytes: Int, timeoutMs: Int, accept: String): ByteArray =
        getIfChanged(url, maxBytes, timeoutMs, accept, null, null).data ?: throw HttpError(304)

    /** Descarga solo si el servidor dice que cambio respecto a las marcas etag / lastMod de la vez anterior. */
    fun getIfChanged(url: String, maxBytes: Int, timeoutMs: Int, accept: String, etag: String?, lastMod: String?): Resp {
        var cur = url
        val seen = HashSet<String>()
        for (hop in 0..5) {
            if (!isHttp(cur)) throw IOException("Dirección no válida")
            if (!seen.add(cur)) throw IOException("La fuente redirige en bucle")
            val c = URL(cur).openConnection() as HttpURLConnection
            try {
                c.connectTimeout = minOf(timeoutMs, 8000)
                c.readTimeout = timeoutMs
                c.instanceFollowRedirects = true
                c.setRequestProperty("User-Agent", UA)
                c.setRequestProperty("Accept", accept)
                c.setRequestProperty("Accept-Language", "es-ES,es;q=0.9,en;q=0.8")
                if (!etag.isNullOrEmpty()) c.setRequestProperty("If-None-Match", etag)
                if (!lastMod.isNullOrEmpty()) c.setRequestProperty("If-Modified-Since", lastMod)
                val code = c.responseCode
                if (code == 304) return Resp(null, etag, lastMod)
                if (code in 300..399) {
                    val loc = c.getHeaderField("Location") ?: throw HttpError(code)
                    cur = URL(URL(cur), loc).toString()
                    continue
                }
                if (code != 200) throw HttpError(code)
                c.inputStream.use { input ->
                    val out = ByteArrayOutputStream()
                    val buf = ByteArray(16384)
                    while (true) {
                        val n = input.read(buf)
                        if (n < 0) break
                        out.write(buf, 0, n)
                        if (out.size() > maxBytes) throw IOException("Respuesta demasiado grande")
                    }
                    return Resp(out.toByteArray(), c.getHeaderField("ETag"), c.getHeaderField("Last-Modified"))
                }
            } finally {
                c.disconnect()
            }
        }
        throw IOException("Demasiadas redirecciones")
    }

    fun post(url: String, body: ByteArray, contentType: String, timeoutMs: Int): ByteArray {
        val c = URL(url).openConnection() as HttpURLConnection
        try {
            c.connectTimeout = timeoutMs
            c.readTimeout = timeoutMs
            c.requestMethod = "POST"
            c.doOutput = true
            c.setRequestProperty("User-Agent", UA)
            c.setRequestProperty("Content-Type", contentType)
            c.setFixedLengthStreamingMode(body.size)
            c.outputStream.use { it.write(body) }
            val code = c.responseCode
            if (code != 200) throw HttpError(code)
            return c.inputStream.use { it.readBytes() }
        } finally {
            c.disconnect()
        }
    }

    fun explain(e: Throwable): String = when (e) {
        is HttpError -> "Error HTTP ${e.code}"
        is SocketTimeoutException -> "Sin respuesta (tiempo agotado)"
        is UnknownHostException -> "Sin conexión o servidor no encontrado"
        is org.xmlpull.v1.XmlPullParserException -> "El contenido no es un RSS válido"
        is org.json.JSONException -> "Respuesta inesperada"
        else -> e.message ?: e.javaClass.simpleName
    }
}

// ---------------------------------------------------------------- imagen de la pagina de la noticia
// Muchas fuentes no ponen imagen en su RSS. Para esas se lee el principio de la pagina de la noticia
// y se toma la imagen que la propia web declara para compartir (og:image / twitter:image).
object PageImg {
    private const val TAGS = "(?:og:image(?::secure_url|:url)?|twitter:image(?::src)?)"
    private val reA = Regex("<meta\\b[^>]*?(?:property|name)\\s*=\\s*[\"']$TAGS[\"'][^>]*?content\\s*=\\s*[\"']([^\"']+)[\"']", RegexOption.IGNORE_CASE)
    private val reB = Regex("<meta\\b[^>]*?content\\s*=\\s*[\"']([^\"']+)[\"'][^>]*?(?:property|name)\\s*=\\s*[\"']$TAGS[\"']", RegexOption.IGNORE_CASE)

    /** Devuelve la direccion de la imagen o null. Bloquea: llamar desde un hilo de fondo. */
    fun find(pageUrl: String): String? {
        if (!Net.isHttp(pageUrl)) return null
        val c = URL(pageUrl).openConnection() as HttpURLConnection
        try {
            c.connectTimeout = 8000
            c.readTimeout = 10000
            c.instanceFollowRedirects = true
            c.setRequestProperty("User-Agent", Net.UA)
            c.setRequestProperty("Accept", "text/html,application/xhtml+xml;q=0.9,*/*;q=0.5")
            c.setRequestProperty("Accept-Language", "es-ES,es;q=0.9,en;q=0.8")
            if (c.responseCode != 200) return null
            val out = ByteArrayOutputStream()
            c.inputStream.use { input ->
                val buf = ByteArray(16384)
                // Las etiquetas estan en la cabecera: basta con el principio de la pagina
                while (out.size() < 400 * 1024) {
                    val n = input.read(buf)
                    if (n < 0) break
                    out.write(buf, 0, n)
                }
            }
            val html = String(out.toByteArray(), Charsets.UTF_8)
            val m = reA.find(html) ?: reB.find(html) ?: return null
            val raw = m.groupValues[1].trim().replace("&amp;", "&")
            val abs = URL(c.url, raw).toString()
            return if (Net.isHttp(abs)) abs else null
        } finally {
            c.disconnect()
        }
    }
}
