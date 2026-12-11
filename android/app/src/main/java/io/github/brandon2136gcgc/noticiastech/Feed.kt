package io.github.brandon2136gcgc.noticiastech

import android.util.Xml
import org.json.JSONArray
import org.json.JSONObject
import org.xmlpull.v1.XmlPullParser
import java.io.ByteArrayInputStream
import java.io.StringReader
import java.net.URL
import java.text.SimpleDateFormat
import java.util.Date
import java.util.Locale

// ---------------------------------------------------------------- lector RSS / Atom
object Feed {
    private const val MAX_PER_FEED = 60
    private const val DAY = 86400000L
    private val reImg = Regex("<img[^>]+?src\\s*=\\s*[\"']([^\"']+)[\"']", RegexOption.IGNORE_CASE)
    private val reBadAmp = Regex("&(?!(?:amp|lt|gt|quot|apos|#\\d{1,7}|#x[0-9a-fA-F]{1,6});)")
    private val reCtl = Regex("[\\x00-\\x08\\x0B\\x0C\\x0E-\\x1F]")
    private val reEnc = Regex("^\\s*<\\?xml[^>]*encoding\\s*=\\s*[\"']([^\"']+)[\"']", RegexOption.IGNORE_CASE)

    /** Devuelve las noticias de la fuente, o null si el servidor dice que no cambio desde la ultima consulta. */
    fun fetch(src: Source): List<Article>? {
        val marks = Repo.feedMarks(src.url)
        val r = Net.getIfChanged(
            src.url, 8 * 1024 * 1024, 12000,
            "application/rss+xml, application/atom+xml, application/xml;q=0.9, text/xml;q=0.8, */*;q=0.5",
            marks.first, marks.second
        )
        val data = r.data ?: return null
        val items = if (src.kind == "epic") Epic.parse(data, src) else parse(data, src)
        // Solo se recuerdan las marcas si la respuesta se pudo leer: asi un fallo se reintenta entero
        Repo.setFeedMarks(src.url, r.etag, r.lastMod)
        return items
    }

    private fun newParser(): XmlPullParser {
        val p = Xml.newPullParser()
        p.setFeature(XmlPullParser.FEATURE_PROCESS_NAMESPACES, false)
        try {
            p.setFeature("http://xmlpull.org/v1/doc/features.html#relaxed", true)
        } catch (e: Exception) {
            // no todos los analizadores aceptan el modo tolerante
        }
        return p
    }

    fun parse(data: ByteArray, src: Source): List<Article> {
        try {
            val p = newParser()
            p.setInput(ByteArrayInputStream(data), null)
            return run(p, src)
        } catch (e: Exception) {
            // Segundo intento: reparar entidades HTML sueltas y caracteres de control
            val head = String(data, 0, minOf(data.size, 200), Charsets.ISO_8859_1)
            var cs = Charsets.UTF_8
            reEnc.find(head)?.let { m ->
                try {
                    cs = charset(m.groupValues[1])
                } catch (ex: Exception) {
                    // codificacion desconocida: se queda UTF-8
                }
            }
            var s = String(data, cs)
            val lt = s.indexOf('<')
            if (lt > 0) s = s.substring(lt)
            s = reCtl.replace(s, "")
            s = reBadAmp.replace(s, "&amp;")
            val p = newParser()
            p.setInput(StringReader(s))
            return run(p, src)
        }
    }

    private fun local(name: String?): String {
        if (name == null) return ""
        val i = name.indexOf(':')
        return if (i >= 0) name.substring(i + 1) else name
    }

    private fun attr(p: XmlPullParser, name: String): String = p.getAttributeValue(null, name) ?: ""

    /** Consume el elemento actual y devuelve todo su texto. */
    private fun text(p: XmlPullParser): String {
        val d = p.depth
        val sb = StringBuilder()
        while (true) {
            val e = p.next()
            if (e == XmlPullParser.END_DOCUMENT) break
            if (e == XmlPullParser.END_TAG && p.depth == d) break
            if (e == XmlPullParser.TEXT) sb.append(p.text ?: "")
        }
        return sb.toString()
    }

    private fun looksImage(url: String): Boolean {
        var u = url.lowercase(Locale.ROOT)
        val q = u.indexOf('?')
        if (q >= 0) u = u.substring(0, q)
        return u.endsWith(".jpg") || u.endsWith(".jpeg") || u.endsWith(".png") || u.endsWith(".webp")
    }

    private fun mediaUrl(p: XmlPullParser, name: String): String? {
        val url = attr(p, "url")
        if (url.isEmpty()) return null
        if (name == "thumbnail") return url
        val medium = attr(p, "medium")
        val type = attr(p, "type")
        if (medium == "image" || type.startsWith("image/", ignoreCase = true)) return url
        if (medium.isEmpty() && type.isEmpty() && looksImage(url)) return url
        return null
    }

    private fun run(p: XmlPullParser, src: Source): List<Article> {
        var res = ArrayList<Article>()
        val now = System.currentTimeMillis()
        val base = URL(src.url)
        var ev = p.eventType
        while (ev != XmlPullParser.END_DOCUMENT) {
            if (ev == XmlPullParser.START_TAG) {
                val n = local(p.name)
                if (n == "item" || n == "entry") {
                    val a = readItem(p, src, now, base)
                    if (a != null) res.add(a)
                }
            }
            ev = p.next()
        }
        if (res.size > MAX_PER_FEED) res = ArrayList(res.sortedByDescending { it.d }.take(MAX_PER_FEED))
        return res
    }

    private fun readItem(p: XmlPullParser, src: Source, now: Long, base: URL): Article? {
        val depth = p.depth
        var title: String? = null
        var link: String? = null
        var guid: String? = null
        var desc: String? = null
        var content: String? = null
        var date: String? = null
        var upd: String? = null
        var img: String? = null

        while (true) {
            val e = p.next()
            if (e == XmlPullParser.END_DOCUMENT) break
            if (e == XmlPullParser.END_TAG && p.depth == depth) break
            if (e != XmlPullParser.START_TAG) continue
            val full = p.name ?: ""
            val media = full.startsWith("media:")
            when (val name = local(full)) {
                "title" -> {
                    val t = text(p)
                    if (!media && title == null) title = t
                }
                "link" -> {
                    val href = attr(p, "href")
                    val rel = attr(p, "rel")
                    val type = attr(p, "type")
                    val t = text(p).trim()
                    if (href.isNotEmpty()) {
                        if ((rel.isEmpty() || rel == "alternate") && link == null) link = href
                        else if (rel == "enclosure" && img == null && type.startsWith("image", ignoreCase = true)) img = href
                    } else if (link == null && t.isNotEmpty()) link = t
                }
                "guid", "id" -> guid = text(p).trim()
                "description", "summary" -> {
                    val t = text(p)
                    if (!media && desc == null) desc = t
                }
                "encoded" -> content = text(p)
                "content" -> {
                    if (media) {
                        val u = mediaUrl(p, name)
                        if (img == null && u != null) img = u
                        text(p)
                    } else {
                        val t = text(p)
                        if (content == null) content = t
                    }
                }
                "thumbnail" -> {
                    val u = mediaUrl(p, name)
                    if (u != null) img = u
                    text(p)
                }
                "enclosure" -> {
                    val type = attr(p, "type")
                    val u = attr(p, "url")
                    if (img == null && type.startsWith("image", ignoreCase = true) && u.isNotEmpty()) img = u
                    text(p)
                }
                "group" -> {
                    // media:group: sus hijos (thumbnail, content) se leen en las siguientes vueltas
                }
                "pubDate", "published", "date", "issued" -> {
                    val t = text(p)
                    if (date == null) date = t
                }
                "updated", "modified" -> {
                    val t = text(p)
                    if (upd == null) upd = t
                }
                else -> text(p)
            }
        }

        if (link == null && Net.isHttp(guid)) link = guid
        val ttl = title
        val lnk = link
        if (ttl.isNullOrBlank() || lnk.isNullOrBlank()) return null
        val abs = try {
            URL(base, lnk.trim()).toString()
        } catch (e: Exception) {
            return null
        }
        if (!Net.isHttp(abs)) return null

        if (img == null) {
            val m = reImg.find((content ?: "") + " " + (desc ?: ""))
            if (m != null) img = m.groupValues[1]
        }
        var image: String? = null
        val rawImg = img
        if (rawImg != null) {
            try {
                val u = URL(base, Txt.decode(rawImg.trim()))
                val path = u.path.lowercase(Locale.ROOT)
                if (Net.isHttp(u.toString()) && !path.endsWith(".gif") && !path.endsWith(".svg")) image = u.toString()
            } catch (e: Exception) {
                image = null
            }
        }

        var d = Txt.date(date) ?: Txt.date(upd) ?: now
        if (d > now + 5 * 60000L) d = now
        if (d < now - Repo.KEEP_DAYS * DAY) return null

        val a = Article()
        a.t = Txt.clean(ttl, 220)
        if (a.t.isEmpty()) return null
        a.l = abs
        a.k = Txt.key(abs)
        var sum = Txt.clean(desc ?: content, 300)
        if (sum.startsWith("Article URL:", ignoreCase = true)) sum = ""
        if (sum.length < 20 && content != null && desc != null) sum = Txt.clean(content, 300)
        a.s = sum
        a.src = src.name
        a.lg = src.lang
        a.i = image
        a.d = d
        a.f = now
        a.c = Classifier.classify(a.t, a.s, src.cat)
        return a
    }
}

// ---------------------------------------------------------------- juegos gratis de Epic Games
// Epic no tiene RSS: se lee el listado JSON publico que usa su propia tienda.
object Epic {
    private val reSlug = Regex("^[A-Za-z0-9][A-Za-z0-9\\-_/]*$")
    private val iso = arrayOf("yyyy-MM-dd'T'HH:mm:ss.SSSXXX", "yyyy-MM-dd'T'HH:mm:ssXXX")

    private fun date(s: String?): Long? {
        if (s.isNullOrEmpty()) return null
        for (p in iso) {
            try {
                val d = SimpleDateFormat(p, Locale.US).parse(s)
                if (d != null) return d.time
            } catch (e: Exception) {
                // siguiente formato
            }
        }
        return null
    }

    private fun day(ms: Long): String = SimpleDateFormat("d 'de' MMMM", Locale("es", "ES")).format(Date(ms))
    private fun hour(ms: Long): String = SimpleDateFormat("HH:mm", Locale.US).format(Date(ms))

    private fun freeOffer(promos: JSONObject, field: String): JSONObject? {
        val groups: JSONArray = promos.optJSONArray(field) ?: return null
        for (g in 0 until groups.length()) {
            val offers = groups.optJSONObject(g)?.optJSONArray("promotionalOffers") ?: continue
            for (o in 0 until offers.length()) {
                val of = offers.optJSONObject(o) ?: continue
                val ds = of.optJSONObject("discountSetting") ?: continue
                if (ds.optInt("discountPercentage", -1) == 0) return of
            }
        }
        return null
    }

    private fun str(o: JSONObject?, key: String): String? {
        if (o == null || o.isNull(key)) return null
        val v = o.optString(key, "")
        return if (v.isEmpty()) null else v
    }

    fun parse(data: ByteArray, src: Source): List<Article> {
        val root = JSONObject(String(data, Charsets.UTF_8))
        val els = root.getJSONObject("data").getJSONObject("Catalog").getJSONObject("searchStore").getJSONArray("elements")
        val res = ArrayList<Article>()
        val now = System.currentTimeMillis()
        for (i in 0 until els.length()) {
            val el = els.optJSONObject(i) ?: continue
            val title = str(el, "title") ?: continue
            val promos = el.optJSONObject("promotions") ?: continue
            val cur = freeOffer(promos, "promotionalOffers")
            val of = cur ?: freeOffer(promos, "upcomingPromotionalOffers") ?: continue
            val start = date(str(of, "startDate")) ?: continue
            val end = date(str(of, "endDate")) ?: continue
            if (end < now) continue

            var slug: String? = null
            val maps = el.optJSONObject("catalogNs")?.optJSONArray("mappings")
            if (maps != null) for (m in 0 until maps.length()) if (slug == null) slug = str(maps.optJSONObject(m), "pageSlug")
            val omaps = el.optJSONArray("offerMappings")
            if (omaps != null) for (m in 0 until omaps.length()) if (slug == null) slug = str(omaps.optJSONObject(m), "pageSlug")
            if (slug == null) slug = str(el, "productSlug")
            if (slug == null) slug = str(el, "urlSlug")
            var sl = slug
            if (sl != null && sl.endsWith("/home")) sl = sl.substring(0, sl.length - 5)
            val link = if (sl != null && reSlug.matches(sl)) "https://store.epicgames.com/es-ES/p/$sl"
            else "https://store.epicgames.com/es-ES/free-games"

            var img: String? = null
            val imgs = el.optJSONArray("keyImages")
            if (imgs != null) {
                for (want in arrayOf("OfferImageWide", "DieselStoreFrontWide", "featuredMedia", "Thumbnail", "OfferImageTall")) {
                    for (k in 0 until imgs.length()) {
                        val ki = imgs.optJSONObject(k) ?: continue
                        val u = str(ki, "url")
                        if (img == null && str(ki, "type") == want && Net.isHttp(u)) img = u
                    }
                    if (img != null) break
                }
            }

            var desc = Txt.clean(str(el, "description") ?: "", 220)
            if (desc == title) desc = ""
            val a = Article()
            a.src = src.name
            a.lg = "es"
            a.c = Cats.GRATIS
            a.i = img
            a.l = link
            a.f = now
            val tag = SimpleDateFormat("yyyyMMdd", Locale.US).format(Date(start))
            if (cur != null) {
                a.t = "Gratis ahora en Epic Games: $title (hasta el ${day(end)})"
                a.s = ("Se puede reclamar gratis y queda para siempre en la cuenta. Disponible del ${day(start)} al ${day(end)}" +
                    " a las ${hour(end)}. $desc").trim()
                a.d = if (start < now - (Repo.KEEP_DAYS - 1) * 86400000L) now - 86400000L else start
                a.k = Txt.key(link) + "|gratis|" + tag
            } else {
                a.t = "Próximamente gratis en Epic Games: $title (desde el ${day(start)})"
                a.s = "Será gratis del ${day(start)} al ${day(end)}. $desc".trim()
                a.d = now
                a.k = Txt.key(link) + "|proximo|" + tag
            }
            res.add(a)
        }
        return res
    }
}
