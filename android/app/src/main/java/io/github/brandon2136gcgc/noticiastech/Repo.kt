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
    const val KEEP_DAYS = 5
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

    /** Marca como leidas todas las noticias de la lista. Devuelve cuantas no lo estaban. */
    fun markAllRead(items: List<Article>): Int {
        var n = 0
        for (a in items) if (read.add(a.k)) n++
        if (n > 0) {
            val copy = synchronized(read) { HashSet(read) }
            prefs.edit().putStringSet("leidas", copy).apply()
        }
        return n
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

    // --- marcas de cada fuente (ETag / Last-Modified) para no volver a bajar lo que no cambio
    private val marks: SharedPreferences by lazy { app.getSharedPreferences("marcas-fuentes", Context.MODE_PRIVATE) }

    fun feedMarks(url: String): Pair<String?, String?> = Pair(marks.getString("e:$url", null), marks.getString("m:$url", null))

    fun setFeedMarks(url: String, etag: String?, lastMod: String?) {
        val e = marks.edit()
        if (etag.isNullOrEmpty()) e.remove("e:$url") else e.putString("e:$url", etag)
        if (lastMod.isNullOrEmpty()) e.remove("m:$url") else e.putString("m:$url", lastMod)
        e.apply()
    }

    /** Las marcas solo valen para esta version de la app y mientras haya noticias guardadas. */
    private fun checkMarks() {
        val ver = Updater.current(app)
        val empty = synchronized(lock) { map.isEmpty() }
        if (empty || marks.getString("version", "") != ver) marks.edit().clear().putString("version", ver).apply()
    }

    /** Consulta todas las fuentes activas. Devuelve las noticias nuevas, o null si ya habia una consulta en marcha. */
    fun refreshBlocking(progress: ((Int, Int) -> Unit)?): List<Article>? {
        if (!refreshing.compareAndSet(false, true)) return null
        try {
            checkMarks()
            val act = sources.filter { it.enabled }
            val fresh = Collections.synchronizedList(ArrayList<Article>())
            if (act.isEmpty()) return ArrayList()
            val pool = Executors.newFixedThreadPool(16)
            val done = AtomicInteger(0)
            val ok = AtomicInteger(0)
            val latch = CountDownLatch(act.size)
            for (s in act) {
                pool.execute {
                    try {
                        val items = Feed.fetch(s)
                        if (items == null) {
                            s.status = "Sin cambios desde la última consulta"
                            ok.incrementAndGet()
                            return@execute
                        }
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
                        ensureTranslating()   // traducir lo que va llegando, sin esperar a las fuentes lentas
                        latch.countDown()
                    }
                }
            }
            // No se espera a las rezagadas: cuando solo quedan unas pocas fuentes se les dan 6 s mas
            // (45 s en total como mucho). Si responden despues, sus noticias entran igual.
            val t0 = System.currentTimeMillis()
            var tail = 0L
            while (!latch.await(400, TimeUnit.MILLISECONDS)) {
                val now = System.currentTimeMillis()
                if (act.size - done.get() <= maxOf(3, act.size / 12)) {
                    if (tail == 0L) tail = now
                    if (now - tail > 6000L) break
                }
                if (now - t0 > 45000L) break
            }
            pool.shutdown()   // sin interrumpir: las rezagadas terminan solas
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
    // Google limita por red a quien le pide demasiado. Por eso: primero solo los titulos (poco texto),
    // los resumenes despues y despacio, y si Google responde con un bloqueo se le deja en paz un buen rato.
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

    private fun setTitle(a: Article, t: String) {
        val tt = t.trim()
        a.te = if (tt.isNotEmpty()) tt else a.t
        if (a.s.isEmpty()) a.se = ""
        a.n = null
    }

    private fun setSummary(a: Article, s: String) {
        val ss = s.trim()
        a.se = if (ss.isNotEmpty()) ss else a.s
        a.n = null
    }

    /** Resumenes que aun estan en ingles (su titulo ya se tradujo). */
    fun pendingSummaries(): Int =
        synchronized(lock) { map.values.count { it.lg == "en" && !it.te.isNullOrEmpty() && it.se == null && it.s.isNotEmpty() } }

    @Volatile private var lastTrFail: Long = 0L

    /** Hasta cuando no se le pide nada al traductor porque Google limito esta red (0 = libre). */
    val trBlockedUntil: Long get() = prefs.getLong("trBloqueo", 0L)

    // Respuestas con las que Google avisa de que esta limitando las peticiones
    private fun isBlock(e: Throwable): Boolean = e is HttpError && (e.code == 429 || e.code == 403 || e.code == 503 || e.code in 300..399)

    private fun blockMsg(until: Long): String = "Google limitó el traductor en esta red; se reintenta a las " +
        java.text.SimpleDateFormat("HH:mm", java.util.Locale.getDefault()).format(java.util.Date(until))

    /** Motivo por el que quedan noticias sin traducir, si se conoce. */
    fun trNote(): String? {
        val until = trBlockedUntil
        if (LocalTr.isDownloading) return "bajando el traductor del teléfono, unos 30 MB"
        if (LocalTr.isReady) return trError
        val local = LocalTr.lastError
        if (local != null) return "no se pudo preparar el traductor del teléfono: $local"
        if (System.currentTimeMillis() < until) return blockMsg(until)
        return trError
    }

    /** Estado del traductor en palabras, para "Acerca de". */
    fun trState(): String = when {
        !translate -> "apagado"
        LocalTr.isReady -> "del teléfono, listo (sin conexión y sin límites)"
        LocalTr.isDownloading -> "bajando los idiomas al teléfono (unos 30 MB); mientras tanto, traductor web"
        LocalTr.lastError != null -> "el del teléfono no se pudo preparar (" + LocalTr.lastError + "); se usa el traductor web"
        else -> "aún no se ha preparado el del teléfono"
    }

    private fun trBlocked() {
        // 5, 10, 20, 40 min y como mucho 1 h entre intentos ("Traducir ahora" reintenta ya)
        val step = minOf(maxOf(prefs.getLong("trEspera", 0L) * 2, 5 * 60000L), 3600000L)
        val until = System.currentTimeMillis() + step
        prefs.edit().putLong("trEspera", step).putLong("trBloqueo", until).apply()
        trError = "Google limitó el traductor en esta red; se reintenta a las " +
            java.text.SimpleDateFormat("HH:mm", java.util.Locale.getDefault()).format(java.util.Date(until))
    }

    private fun trOk() {
        if (prefs.getLong("trEspera", 0L) != 0L) prefs.edit().putLong("trEspera", 0L).putLong("trBloqueo", 0L).apply()
    }

    /** Arranca la traduccion en segundo plano si queda algo pendiente y no hay ya una en marcha.
     *  Tras un fallo espera dos minutos; tras un bloqueo de Google, lo que diga trBlockedUntil. */
    fun ensureTranslating() {
        if (!translate || translating.get()) return
        val now = System.currentTimeMillis()
        if (now - lastTrFail < 120000L) return   // el bloqueo de Google solo frena al traductor web: lo decide translateBlocking
        if (pendingTranslation() == 0 && pendingSummaries() == 0) return
        Thread { translateBlocking(600000L) }.start()
    }

    /** "Traducir ahora": olvida las esperas tras un fallo o un limite de Google y traduce ya. Devuelve cuantas faltan. */
    fun forceTranslate(): Int {
        if (!translate) translate = true
        lastTrFail = 0L
        prefs.edit().putLong("trEspera", 0L).putLong("trBloqueo", 0L).apply()
        val n = pendingTranslation() + pendingSummaries()
        if (n > 0) ensureTranslating()
        return n
    }

    /** Traduce por lotes una linea por noticia. Devuelve false si hubo que parar por un fallo o un bloqueo. */
    private fun runBatches(
        pend: List<Article>, maxItems: Int, pauseMs: Long, limit: Long,
        text: (Article) -> String, set: (Article, String) -> Unit
    ): Boolean {
        var i = 0
        var fails = 0
        while (i < pend.size && translate && System.currentTimeMillis() < limit) {
            val start = i
            val batch = ArrayList<Article>()
            val lines = ArrayList<String>()
            var chars = 0
            while (i < pend.size && batch.size < maxItems) {
                val line = text(pend[i]).replace('\n', ' ').replace('\r', ' ')
                if (batch.isNotEmpty() && chars + line.length + 1 > 3600) break
                batch.add(pend[i])
                lines.add(line)
                chars += line.length + 1
                i++
            }
            try {
                val res = callTranslate(lines)
                if (res.size == lines.size) {
                    for (k in batch.indices) set(batch[k], res[k])
                } else {
                    // el servicio unio o partio lineas: una por una, despacio
                    for (k in batch.indices) {
                        set(batch[k], callTranslate(listOf(lines[k])).joinToString(" "))
                        Thread.sleep(500)
                    }
                }
                fails = 0
                trOk()
            } catch (e: Exception) {
                if (isBlock(e)) {
                    trBlocked()
                    return false
                }
                trError = Net.explain(e)
                fails++
                if (fails >= 3) {
                    lastTrFail = System.currentTimeMillis()
                    return false
                }
                Thread.sleep(4000L * fails)
                i = start
                continue
            }
            ping(false)
            Thread.sleep(pauseMs)
        }
        return true
    }

    /** Traduce con el traductor del telefono, una a una. Lanza una excepcion si el traductor falla. */
    private fun runLocal(limit: Long) {
        var n = 0
        val titles = snapshot().filter { it.lg == "en" && it.te.isNullOrEmpty() }.sortedByDescending { it.d }
        for (a in titles) {
            if (!translate || System.currentTimeMillis() > limit) return
            setTitle(a, LocalTr.translate(a.t.replace('\n', ' ')))
            if (++n % 8 == 0) ping(false)
            if (n % 300 == 0) save()
        }
        ping(true)
        val sums = snapshot().filter { it.lg == "en" && !it.te.isNullOrEmpty() && it.se == null && it.s.isNotEmpty() }
            .sortedByDescending { it.d }
        for (a in sums) {
            if (!translate || System.currentTimeMillis() > limit) return
            setSummary(a, LocalTr.translate(a.s.replace('\n', ' ')))
            if (++n % 8 == 0) ping(false)
            if (n % 300 == 0) save()
        }
    }

    /** Traduce lo pendiente, primero lo mas reciente, durante maxMs como mucho.
     *  Usa el traductor del telefono si ya tiene sus modelos; si no, el traductor web (salvo que Google lo este limitando). */
    fun translateBlocking(maxMs: Long) {
        if (!translate) return
        if (!translating.compareAndSet(false, true)) return
        try {
            val limit = System.currentTimeMillis() + maxMs
            var local = false
            try {
                if (LocalTr.ready()) {
                    local = true
                    trError = null
                    runLocal(limit)
                }
            } catch (e: Throwable) {
                // el traductor del telefono fallo: esta vez se usa el web
                local = false
                LocalTr.lastError = (e.cause ?: e).message ?: e.javaClass.simpleName
                LocalTr.reset()
            }
            if (!local && System.currentTimeMillis() >= trBlockedUntil) {
                trError = null
                val titles = snapshot().filter { it.lg == "en" && it.te.isNullOrEmpty() }.sortedByDescending { it.d }
                if (runBatches(titles, 30, 1500L, limit, { it.t }, { a, r -> setTitle(a, r) })) {
                    val sums = snapshot().filter { it.lg == "en" && !it.te.isNullOrEmpty() && it.se == null && it.s.isNotEmpty() }
                        .sortedByDescending { it.d }
                    runBatches(sums, 12, 4000L, limit, { it.s }, { a, r -> setSummary(a, r) })
                }
            }
        } catch (e: Exception) {
            trError = Net.explain(e)
            lastTrFail = System.currentTimeMillis()
        } finally {
            try {
                save()
            } catch (e: Exception) {
                // se guardara en la siguiente pasada
            }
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

    @Synchronized private fun save() {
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

    private val tried: MutableSet<String> = Collections.synchronizedSet(HashSet<String>())   // noticias cuya pagina ya se consulto

    /** Miniatura de una noticia. Si el RSS no traia imagen, la busca una vez en la pagina de la noticia. */
    fun loadFor(a: Article, view: ImageView, w: Int, h: Int) {
        val img = a.i
        if (!img.isNullOrEmpty()) {
            load(img, view, w, h)
            return
        }
        val key = "pagina:" + a.k
        view.tag = key
        view.setImageDrawable(null)
        if (!Net.isHttp(a.l) || !tried.add(a.k)) return
        pool.execute {
            val found: String? = try {
                PageImg.find(a.l)
            } catch (e: Throwable) {
                null
            }
            if (found != null) {
                if (a.i.isNullOrEmpty()) a.i = found
                main.post { if (view.tag == key) load(found, view, w, h) }
            }
        }
    }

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
