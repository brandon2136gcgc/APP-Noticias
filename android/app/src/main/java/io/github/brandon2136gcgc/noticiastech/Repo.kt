package io.github.brandon2136gcgc.noticiastech

import android.content.Context
import android.content.SharedPreferences
import android.graphics.Bitmap
import android.graphics.BitmapFactory
import android.os.Handler
import android.os.Looper
import android.util.LruCache
import android.widget.ImageView
import org.json.JSONArray
import org.json.JSONObject
import java.io.File
import java.net.URLEncoder
import java.util.Collections
import java.util.concurrent.CountDownLatch
import java.util.concurrent.Executors
import java.util.concurrent.TimeUnit
import java.util.concurrent.atomic.AtomicBoolean
import java.util.concurrent.atomic.AtomicInteger

// ---------------------------------------------------------------- almacen, ajustes, actualizacion y traduccion
object Repo {
    const val KEEP_DAYS = 7
    private const val MAX_ITEMS = 3000
    private const val DAY = 86400000L

    private lateinit var app: Context
    private lateinit var prefs: SharedPreferences
    private var inited = false
    private val main = Handler(Looper.getMainLooper())
    private val lock = Any()
    private val map = HashMap<String, Article>()
    private val read: MutableSet<String> = Collections.synchronizedSet(HashSet<String>())

    val sources: List<Source> by lazy { Sources.all() }
    val refreshing = AtomicBoolean(false)
    private val translating = AtomicBoolean(false)

    @Volatile var lastRefresh: Long = 0L
    @Volatile var okSources: Int = -1
    @Volatile var newSince: Long = Long.MAX_VALUE
    @Volatile var firstRun: Boolean = false
    @Volatile var trError: String? = null
    @Volatile var visible: Boolean = false
    @Volatile private var lastPing: Long = 0L

    /** Se llama en el hilo principal cuando cambian los datos. */
    var listener: (() -> Unit)? = null

    @Synchronized
    fun init(ctx: Context) {
        if (inited) return
        app = ctx.applicationContext
        prefs = app.getSharedPreferences("ajustes", Context.MODE_PRIVATE)
        val off = prefs.getStringSet("desactivadas", emptySet()) ?: emptySet()
        for (s in sources) if (off.contains(s.url)) s.enabled = false
        read.addAll(prefs.getStringSet("leidas", emptySet()) ?: emptySet())
        lastRefresh = prefs.getLong("actualizado", 0L)
        val seen = prefs.getLong("visto", 0L)
        firstRun = seen == 0L
        newSince = if (seen == 0L) Long.MAX_VALUE else seen
        load()
        inited = true
    }

    // --- ajustes
    var lang: String
        get() = prefs.getString("idioma", "todos") ?: "todos"
        set(v) = prefs.edit().putString("idioma", v).apply()
    var translate: Boolean
        get() = prefs.getBoolean("traducir", true)
        set(v) = prefs.edit().putBoolean("traducir", v).apply()
    var notifyNews: Boolean
        get() = prefs.getBoolean("avisarNoticias", true)
        set(v) = prefs.edit().putBoolean("avisarNoticias", v).apply()
    var notifyFree: Boolean
        get() = prefs.getBoolean("avisarGratis", true)
        set(v) = prefs.edit().putBoolean("avisarGratis", v).apply()
    var backgroundMin: Int
        get() = prefs.getInt("cadaMin", 60)
        set(v) = prefs.edit().putInt("cadaMin", v).apply()
    var lastExit: Long
        get() = prefs.getLong("salida", 0L)
        set(v) = prefs.edit().putLong("salida", v).apply()

    fun markSeen(time: Long) {
        newSince = time
        firstRun = false
        prefs.edit().putLong("visto", time).apply()
    }

    fun saveDisabled() {
        prefs.edit().putStringSet("desactivadas", sources.filter { !it.enabled }.map { it.url }.toHashSet()).apply()
    }

    // --- lectura
    fun isRead(a: Article): Boolean = read.contains(a.k)
    fun isNew(a: Article): Boolean = a.f > newSince && !read.contains(a.k)
    fun markRead(a: Article, value: Boolean) {
        if (value) read.add(a.k) else read.remove(a.k)
        val copy = synchronized(read) { HashSet(read) }
        prefs.edit().putStringSet("leidas", copy).apply()
    }

    fun title(a: Article): String {
        val t = a.te
        return if (translate && !t.isNullOrEmpty()) t else a.t
    }

    fun summary(a: Article): String {
        val s = a.se
        return if (translate && !a.te.isNullOrEmpty() && s != null) s else a.s
    }

    fun isTranslated(a: Article): Boolean = translate && a.lg == "en" && !a.te.isNullOrEmpty()

    fun snapshot(): List<Article> = synchronized(lock) { ArrayList(map.values) }
    fun count(): Int = synchronized(lock) { map.size }
    fun pendingTranslation(): Int = synchronized(lock) { map.values.count { it.lg == "en" && it.te.isNullOrEmpty() } }

    private fun ping(force: Boolean) {
        val now = System.currentTimeMillis()
        if (!force && now - lastPing < 1500) return
        lastPing = now
        main.post { listener?.invoke() }
    }

    private fun merge(items: List<Article>, added: MutableList<Article>) {
        synchronized(lock) {
            for (a in items) {
                val old = map[a.k]
                if (old != null) {
                    if (old.i.isNullOrEmpty() && !a.i.isNullOrEmpty()) old.i = a.i
                    if (old.s.isEmpty() && a.s.isNotEmpty()) {
                        old.s = a.s
                        old.n = null
                    }
                    if (a.c == Cats.GRATIS) old.c = Cats.GRATIS
                    continue
                }
                map[a.k] = a
                added.add(a)
            }
        }
    }

    private fun prune() {
        synchronized(lock) {
            val min = System.currentTimeMillis() - KEEP_DAYS * DAY
            val it = map.values.iterator()
            while (it.hasNext()) if (it.next().d < min) it.remove()
            if (map.size > MAX_ITEMS) {
                for (a in map.values.sortedByDescending { x -> x.d }.drop(MAX_ITEMS)) map.remove(a.k)
            }
        }
    }

    /** Consulta todas las fuentes activas. Devuelve las noticias nuevas, o null si ya habia una consulta en marcha. */
    fun refreshBlocking(progress: ((Int, Int) -> Unit)?): List<Article>? {
        if (!refreshing.compareAndSet(false, true)) return null
        try {
            val act = sources.filter { it.enabled }
            val fresh = Collections.synchronizedList(ArrayList<Article>())
            if (act.isEmpty()) return ArrayList()
            val pool = Executors.newFixedThreadPool(10)
            val done = AtomicInteger(0)
            val ok = AtomicInteger(0)
            val latch = CountDownLatch(act.size)
            for (s in act) {
                pool.execute {
                    try {
                        val items = Feed.fetch(s)
                        s.count = items.size
                        s.status = if (items.isNotEmpty()) "Correcto" else "Sin noticias recientes"
                        ok.incrementAndGet()
                        merge(items, fresh)
                    } catch (e: Throwable) {
                        s.count = -1
                        s.status = Net.explain(e)
                    } finally {
                        progress?.invoke(done.incrementAndGet(), act.size)
                        ping(false)
                        latch.countDown()
                    }
                }
            }
            latch.await(150, TimeUnit.SECONDS)
            pool.shutdownNow()
            prune()
            okSources = ok.get()
            if (ok.get() > 0) {
                lastRefresh = System.currentTimeMillis()
                prefs.edit().putLong("actualizado", lastRefresh).apply()
                if (newSince == Long.MAX_VALUE) {
                    newSince = lastRefresh
                    prefs.edit().putLong("visto", lastRefresh).apply()
                }
            }
            save()
            return synchronized(fresh) { ArrayList(fresh) }
        } finally {
            refreshing.set(false)
            ping(true)
        }
    }

    // --- traduccion ingles -> espanol (servicio web gratuito de Google, no oficial)
    private fun callTranslate(lines: List<String>): List<String> {
        val body = ("q=" + URLEncoder.encode(lines.joinToString("\n"), "UTF-8")).toByteArray(Charsets.UTF_8)
        val raw = Net.post(
            "https://translate.googleapis.com/translate_a/single?client=gtx&sl=en&tl=es&dt=t",
            body, "application/x-www-form-urlencoded;charset=UTF-8", 20000
        )
        val segs = JSONArray(String(raw, Charsets.UTF_8)).getJSONArray(0)
        val sb = StringBuilder()
        for (i in 0 until segs.length()) {
            val seg = segs.optJSONArray(i) ?: continue
            if (!seg.isNull(0)) sb.append(seg.optString(0, ""))
        }
        return sb.toString().split('\n')
    }

    private fun setTr(a: Article, t: String?, s: String?) {
        val tt = (t ?: "").trim()
        a.se = if (a.s.isEmpty()) "" else (s ?: "").trim()
        a.te = if (tt.isNotEmpty()) tt else a.t
        a.n = null
    }

    @Volatile private var lastTrFail: Long = 0L

    /** Arranca la traduccion en segundo plano si queda algo pendiente y no hay ya una en marcha.
     *  Tras un fallo del traductor espera un minuto antes de reintentar. */
    fun ensureTranslating() {
        if (!translate || translating.get() || refreshing.get()) return
        if (System.currentTimeMillis() - lastTrFail < 60000L) return
        if (pendingTranslation() == 0) return
        Thread { translateBlocking(600000L) }.start()
    }

    /** Traduce lo pendiente, primero lo mas reciente, durante maxMs como mucho. */
    fun translateBlocking(maxMs: Long) {
        if (!translate) return
        if (!translating.compareAndSet(false, true)) return
        try {
            trError = null
            val pend = snapshot().filter { it.lg == "en" && it.te.isNullOrEmpty() }.sortedByDescending { it.d }
            val limit = System.currentTimeMillis() + maxMs
            var i = 0
            var fails = 0
            while (i < pend.size && translate && System.currentTimeMillis() < limit) {
                val batch = ArrayList<Article>()
                val lines = ArrayList<String>()
                var chars = 0
                val start = i
                while (i < pend.size && batch.size < 12) {
                    val a = pend[i]
                    val len = a.t.length + a.s.length + 2
                    if (batch.isNotEmpty() && chars + len > 3600) break
                    batch.add(a)
                    lines.add(a.t.replace('\n', ' '))
                    lines.add(if (a.s.isEmpty()) "-" else a.s.replace('\n', ' '))
                    chars += len
                    i++
                }
                try {
                    val res = callTranslate(lines)
                    if (res.size == lines.size) {
                        for (k in batch.indices) setTr(batch[k], res[2 * k], res[2 * k + 1])
                    } else {
                        for (a in batch) {
                            val t = callTranslate(listOf(a.t)).joinToString(" ")
                            val s = if (a.s.isEmpty()) "" else callTranslate(listOf(a.s)).joinToString(" ")
                            setTr(a, t, s)
                            Thread.sleep(150)
                        }
                    }
                    fails = 0
                } catch (e: Exception) {
                    trError = Net.explain(e)
                    fails++
                    if (fails >= 3) {
                        lastTrFail = System.currentTimeMillis()
                        break
                    }
                    Thread.sleep(4000L * fails)
                    i = start
                    continue
                }
                ping(false)
                Thread.sleep(300)
            }
            save()
        } catch (e: Exception) {
            trError = Net.explain(e)
            lastTrFail = System.currentTimeMillis()
        } finally {
            translating.set(false)
            ping(true)
        }
    }

    // --- disco
    private fun file(): File = File(app.filesDir, "noticias.json")

    private fun load() {
        try {
            val f = file()
            if (!f.exists()) return
            val arr = JSONArray(f.readText(Charsets.UTF_8))
            val min = System.currentTimeMillis() - KEEP_DAYS * DAY
            synchronized(lock) {
                for (i in 0 until arr.length()) {
                    val o = arr.optJSONObject(i) ?: continue
                    val a = Article()
                    a.k = o.optString("k", "")
                    a.t = o.optString("t", "")
                    a.l = o.optString("l", "")
                    a.s = o.optString("s", "")
                    a.src = o.optString("src", "")
                    a.c = o.optString("c", Cats.GEN)
                    a.lg = o.optString("lg", "es")
                    a.i = if (o.isNull("i")) null else o.optString("i", "")
                    a.d = o.optLong("d", 0L)
                    a.f = o.optLong("f", 0L)
                    a.te = if (o.isNull("te")) null else o.optString("te", "")
                    a.se = if (o.isNull("se")) null else o.optString("se", "")
                    if (a.k.isNotEmpty() && a.t.isNotEmpty() && Net.isHttp(a.l) && a.d >= min) map[a.k] = a
                }
            }
        } catch (e: Exception) {
            // archivo dañado: se empieza de cero
        }
    }

    private fun save() {
        try {
            val arr = JSONArray()
            for (a in snapshot()) {
                val o = JSONObject()
                o.put("k", a.k); o.put("t", a.t); o.put("l", a.l); o.put("s", a.s); o.put("src", a.src)
                o.put("c", a.c); o.put("lg", a.lg); o.put("d", a.d); o.put("f", a.f)
                if (a.i != null) o.put("i", a.i)
                if (a.te != null) o.put("te", a.te)
                if (a.se != null) o.put("se", a.se)
                arr.put(o)
            }
            val tmp = File(app.filesDir, "noticias.json.tmp")
            tmp.writeText(arr.toString(), Charsets.UTF_8)
            val dst = file()
            if (dst.exists()) dst.delete()
            tmp.renameTo(dst)
            // quitar de "leidas" lo que ya no existe
            val alive = synchronized(lock) { HashSet(map.keys) }
            val copy = synchronized(read) {
                read.retainAll(alive)
                HashSet(read)
            }
            prefs.edit().putStringSet("leidas", copy).apply()
        } catch (e: Exception) {
            // sin espacio o sin permiso: se reintenta en la siguiente actualizacion
        }
    }
}

// ---------------------------------------------------------------- miniaturas (descarga perezosa con cache en memoria)
object Thumbs {
    private val cache = object : LruCache<String, Bitmap>((Runtime.getRuntime().maxMemory() / 1024 / 8).toInt()) {
        override fun sizeOf(key: String, value: Bitmap): Int = value.byteCount / 1024
    }
    private val failed: MutableSet<String> = Collections.synchronizedSet(HashSet<String>())
    private val pool = Executors.newFixedThreadPool(4)
    private val main = Handler(Looper.getMainLooper())

    fun load(url: String?, view: ImageView, w: Int, h: Int) {
        view.tag = url
        if (url == null || failed.contains(url)) {
            view.setImageDrawable(null)
            return
        }
        val hit = cache.get(url)
        if (hit != null) {
            view.setImageBitmap(hit)
            return
        }
        view.setImageDrawable(null)
        pool.execute {
            if (view.tag != url) return@execute   // la tarjeta ya muestra otra noticia
            val bmp: Bitmap? = try {
                decode(Net.get(url, 6 * 1024 * 1024, 12000, "image/webp,image/jpeg,image/png,image/*;q=0.8,*/*;q=0.5"), w, h)
            } catch (e: Throwable) {
                null
            }
            if (bmp == null) failed.add(url) else cache.put(url, bmp)
            if (bmp != null) main.post { if (view.tag == url) view.setImageBitmap(bmp) }
        }
    }

    private fun decode(data: ByteArray, w: Int, h: Int): Bitmap? {
        val o = BitmapFactory.Options()
        o.inJustDecodeBounds = true
        BitmapFactory.decodeByteArray(data, 0, data.size, o)
        if (o.outWidth < 80 || o.outHeight < 50) return null
        var sample = 1
        while (o.outWidth / (sample * 2) >= w && o.outHeight / (sample * 2) >= h) sample *= 2
        val o2 = BitmapFactory.Options()
        o2.inSampleSize = sample
        o2.inPreferredConfig = Bitmap.Config.RGB_565
        return BitmapFactory.decodeByteArray(data, 0, data.size, o2)
    }
}
