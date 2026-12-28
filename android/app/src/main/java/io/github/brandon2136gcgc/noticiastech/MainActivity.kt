package io.github.brandon2136gcgc.noticiastech

import android.Manifest
import android.app.Activity
import android.app.AlertDialog
import android.content.ClipData
import android.content.ClipboardManager
import android.content.Context
import android.content.Intent
import android.content.pm.PackageManager
import android.graphics.Typeface
import android.graphics.drawable.GradientDrawable
import android.net.Uri
import android.os.Build
import android.os.Bundle
import android.os.Handler
import android.os.Looper
import android.text.Editable
import android.text.SpannableStringBuilder
import android.text.Spanned
import android.text.TextUtils
import android.text.TextWatcher
import android.text.style.ForegroundColorSpan
import android.util.TypedValue
import android.view.Gravity
import android.view.View
import android.view.ViewGroup
import android.view.inputmethod.InputMethodManager
import android.widget.EditText
import android.widget.FrameLayout
import android.widget.HorizontalScrollView
import android.widget.ImageButton
import android.widget.ImageView
import android.widget.LinearLayout
import android.widget.PopupMenu
import android.widget.TextView
import android.widget.Toast
import androidx.recyclerview.widget.LinearLayoutManager
import androidx.recyclerview.widget.RecyclerView
import androidx.swiperefreshlayout.widget.SwipeRefreshLayout
import java.text.SimpleDateFormat
import java.util.Calendar
import java.util.Date
import java.util.Locale

class MainActivity : Activity() {
    private lateinit var list: RecyclerView
    private lateinit var swipe: SwipeRefreshLayout
    private lateinit var chipRow: LinearLayout
    private lateinit var status: TextView
    private lateinit var searchBox: EditText
    private lateinit var empty: TextView
    private val chips = LinkedHashMap<String, TextView>()
    private val adapter = NewsAdapter()
    private val ui = Handler(Looper.getMainLooper())
    private var cat = Cats.NUEVAS   // al abrir se muestra la seccion Nuevas (pedido del usuario)
    private var query = ""
    private var progress: String? = null
    private val searchRun = Runnable { rebuild(false) }
    private val tick = object : Runnable {
        override fun run() {
            if (!Repo.refreshing.get() && System.currentTimeMillis() - Repo.lastRefresh > 30 * 60000L) startRefresh()
            else {
                Repo.ensureTranslating()
                updateStatus()
            }
            ui.postDelayed(this, 60000L)
        }
    }

    private fun dp(v: Int): Int = (v * resources.displayMetrics.density + 0.5f).toInt()

    /** Mezcla dos colores: t = 0 da a, t = 1 da b. */
    private fun mix(a: Int, b: Int, t: Float): Int {
        fun ch(shift: Int): Int {
            val x = (a shr shift) and 0xFF
            val y = (b shr shift) and 0xFF
            return (x + (y - x) * t).toInt().coerceIn(0, 255)
        }
        return (0xFF shl 24) or (ch(16) shl 16) or (ch(8) shl 8) or ch(0)
    }

    private fun round(color: Int, radius: Int, stroke: Int = 0): GradientDrawable {
        val g = GradientDrawable()
        g.setColor(color)
        g.cornerRadius = dp(radius).toFloat()
        if (stroke != 0) g.setStroke(dp(1), stroke)
        return g
    }

    private fun label(text: String, sp: Float, color: Int, bold: Boolean = false): TextView {
        val t = TextView(this)
        t.text = text
        t.setTextSize(TypedValue.COMPLEX_UNIT_SP, sp)
        t.setTextColor(color)
        if (bold) t.typeface = Typeface.DEFAULT_BOLD
        return t
    }

    // ------------------------------------------------------------ ciclo de vida
    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        Repo.init(this)
        Notifier.channels(this)
        buildUi()
        if (Repo.firstRun) cat = Cats.TODAS   // la primera vez aun no hay "nuevas": se empieza en Todas
        handleIntent(intent)
        rebuild(false)
        Work.schedule(this)
        if (Build.VERSION.SDK_INT >= 33 && (Repo.notifyNews || Repo.notifyFree) &&
            checkSelfPermission(Manifest.permission.POST_NOTIFICATIONS) != PackageManager.PERMISSION_GRANTED
        ) requestPermissions(arrayOf(Manifest.permission.POST_NOTIFICATIONS), 1)
    }

    override fun onNewIntent(intent: Intent?) {
        super.onNewIntent(intent)
        handleIntent(intent)
        rebuild(false)
    }

    private fun handleIntent(i: Intent?) {
        val c = i?.getStringExtra("cat") ?: return
        if (chips.containsKey(c)) cat = c
    }

    override fun onStart() {
        super.onStart()
        Repo.visible = true
        Repo.listener = {
            if (!Repo.refreshing.get()) {
                swipe.isRefreshing = false
                Repo.ensureTranslating()
            }
            rebuild(true)
        }
        Repo.ensureTranslating()
        val exit = Repo.lastExit
        val now = System.currentTimeMillis()
        // "Nuevas" = lo que llego desde la ultima vez que se dejo la app un buen rato
        if (exit > 0 && now - exit > 20 * 60000L && Repo.newSince != Long.MAX_VALUE) Repo.markSeen(exit)
        rebuild(true)
        if (now - Repo.lastRefresh > 10 * 60000L) startRefresh()
        checkUpdate(false)
        ui.removeCallbacks(tick)
        ui.postDelayed(tick, 60000L)
    }

    override fun onStop() {
        super.onStop()
        Repo.visible = false
        Repo.listener = null
        Repo.lastExit = System.currentTimeMillis()
        ui.removeCallbacks(tick)
    }

    @Deprecated("Deprecated in Java")
    override fun onBackPressed() {
        if (searchBox.visibility == View.VISIBLE) toggleSearch() else super.onBackPressed()
    }

    // ------------------------------------------------------------ interfaz
    private fun buildUi() {
        val root = LinearLayout(this)
        root.orientation = LinearLayout.VERTICAL
        root.setBackgroundColor(Col.BG)

        // barra superior
        val bar = LinearLayout(this)
        bar.orientation = LinearLayout.HORIZONTAL
        bar.gravity = Gravity.CENTER_VERTICAL
        bar.setPadding(dp(16), dp(10), dp(6), dp(6))
        val logo = ImageView(this)
        logo.setImageResource(R.drawable.ic_launcher)
        bar.addView(logo, LinearLayout.LayoutParams(dp(30), dp(30)))
        val title = label("Noticias Tech", 20f, Col.TEXT, true)
        val tlp = LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WRAP_CONTENT, 1f)
        tlp.leftMargin = dp(10)
        bar.addView(title, tlp)
        bar.addView(iconButton(android.R.drawable.ic_menu_search, "Buscar") { toggleSearch() })
        bar.addView(iconButton(R.drawable.ic_done_all, "Marcar todas como leídas") { markAllRead() })
        bar.addView(iconButton(R.drawable.ic_translate, "Traducir") { translateNow() })
        val more = iconButton(android.R.drawable.ic_menu_more, "Opciones") { }
        more.setOnClickListener { showMenu(more) }
        bar.addView(more)
        root.addView(bar)

        // buscador (oculto hasta tocar la lupa)
        searchBox = EditText(this)
        searchBox.hint = "Buscar en las noticias…"
        searchBox.setHintTextColor(Col.FAINT)
        searchBox.setTextColor(Col.TEXT)
        searchBox.setTextSize(TypedValue.COMPLEX_UNIT_SP, 15f)
        searchBox.setSingleLine(true)
        searchBox.background = round(Col.CARD, 10, Col.LINE)
        searchBox.setPadding(dp(14), dp(10), dp(14), dp(10))
        searchBox.visibility = View.GONE
        searchBox.addTextChangedListener(object : TextWatcher {
            override fun beforeTextChanged(s: CharSequence?, start: Int, count: Int, after: Int) {}
            override fun onTextChanged(s: CharSequence?, start: Int, before: Int, count: Int) {}
            override fun afterTextChanged(s: Editable?) {
                query = Txt.norm(s?.toString()?.trim())
                ui.removeCallbacks(searchRun)
                ui.postDelayed(searchRun, 250)
            }
        })
        val slp = LinearLayout.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.WRAP_CONTENT)
        slp.setMargins(dp(12), dp(2), dp(12), dp(6))
        root.addView(searchBox, slp)

        // secciones
        val scroll = HorizontalScrollView(this)
        scroll.isHorizontalScrollBarEnabled = false
        chipRow = LinearLayout(this)
        chipRow.orientation = LinearLayout.HORIZONTAL
        chipRow.setPadding(dp(10), dp(4), dp(10), dp(8))
        for (name in listOf(Cats.NUEVAS, Cats.TODAS) + Cats.ALL) {
            val chip = label(name, 13.5f, Col.DIM)
            chip.setPadding(dp(13), dp(7), dp(13), dp(7))
            chip.setOnClickListener {
                cat = name
                rebuild(false)
            }
            val lp = LinearLayout.LayoutParams(ViewGroup.LayoutParams.WRAP_CONTENT, ViewGroup.LayoutParams.WRAP_CONTENT)
            lp.setMargins(dp(3), 0, dp(3), 0)
            chipRow.addView(chip, lp)
            chips[name] = chip
        }
        scroll.addView(chipRow)
        root.addView(scroll)

        // lista
        val frame = FrameLayout(this)
        swipe = SwipeRefreshLayout(this)
        swipe.setColorSchemeColors(Col.ACCENT)
        swipe.setProgressBackgroundColorSchemeColor(Col.CARD)
        swipe.setOnRefreshListener { startRefresh() }
        list = RecyclerView(this)
        list.layoutManager = LinearLayoutManager(this)
        list.adapter = adapter
        list.setHasFixedSize(true)
        list.clipToPadding = false
        list.setPadding(0, 0, 0, dp(12))
        swipe.addView(list, ViewGroup.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.MATCH_PARENT))
        frame.addView(swipe, FrameLayout.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.MATCH_PARENT))
        empty = label("", 15f, Col.DIM)
        empty.gravity = Gravity.CENTER
        empty.setPadding(dp(32), 0, dp(32), 0)
        frame.addView(empty, FrameLayout.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.MATCH_PARENT))
        root.addView(frame, LinearLayout.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, 0, 1f))

        // estado
        status = label("", 11.5f, Col.FAINT)
        status.setSingleLine(true)
        status.ellipsize = TextUtils.TruncateAt.END
        status.setPadding(dp(14), dp(5), dp(14), dp(6))
        status.setBackgroundColor(Col.SIDE)
        root.addView(status)

        setContentView(root)
    }

    private fun iconButton(res: Int, desc: String, onClick: () -> Unit): ImageButton {
        val b = ImageButton(this)
        b.setImageResource(res)
        b.setColorFilter(Col.DIM)
        b.setBackgroundColor(0)
        b.contentDescription = desc
        b.setPadding(dp(9), dp(9), dp(9), dp(9))
        b.scaleType = ImageView.ScaleType.FIT_CENTER
        b.layoutParams = LinearLayout.LayoutParams(dp(44), dp(44))
        b.setOnClickListener { onClick() }
        return b
    }

    // Boton "Traducir": olvida las esperas y traduce ya lo que este en ingles
    private fun translateNow() {
        val n = Repo.forceTranslate()
        Toast.makeText(this, if (n == 0) "Todas las noticias ya están traducidas" else "Traduciendo $n textos…", Toast.LENGTH_SHORT).show()
        rebuild(true)
    }

    private fun toggleSearch() {
        val imm = getSystemService(Context.INPUT_METHOD_SERVICE) as InputMethodManager
        if (searchBox.visibility == View.VISIBLE) {
            searchBox.setText("")
            searchBox.visibility = View.GONE
            imm.hideSoftInputFromWindow(searchBox.windowToken, 0)
        } else {
            searchBox.visibility = View.VISIBLE
            searchBox.requestFocus()
            imm.showSoftInput(searchBox, InputMethodManager.SHOW_IMPLICIT)
        }
    }

    // ------------------------------------------------------------ menu de opciones
    private fun showMenu(anchor: View) {
        val m = PopupMenu(this, anchor)
        m.menu.add(0, 11, 0, "Traducir ahora")
        m.menu.add(0, 2, 0, "Traducir al español").setCheckable(true).setChecked(Repo.translate)
        m.menu.add(0, 3, 0, "Avisar de juegos gratis").setCheckable(true).setChecked(Repo.notifyFree)
        m.menu.add(0, 4, 0, "Avisar de noticias nuevas").setCheckable(true).setChecked(Repo.notifyNews)
        m.menu.add(0, 5, 0, "Buscar novedades cada…")
        m.menu.add(0, 6, 0, "Fuentes de noticias…")
        m.menu.add(0, 10, 0, "Marcar todas como leídas")
        m.menu.add(0, 7, 0, "Marcar todo como visto")
        m.menu.add(0, 9, 0, "Buscar actualización de la app")
        m.menu.add(0, 8, 0, "Acerca de")
        m.setOnMenuItemClickListener { item ->
            when (item.itemId) {
                2 -> {
                    Repo.translate = !Repo.translate
                    rebuild(true)
                    Repo.ensureTranslating()
                }
                3 -> {
                    Repo.notifyFree = !Repo.notifyFree
                    Work.schedule(this)
                }
                4 -> {
                    Repo.notifyNews = !Repo.notifyNews
                    Work.schedule(this)
                }
                5 -> {
                    val mins = arrayOf(30, 60, 180, 360)
                    choose("Buscar novedades en segundo plano cada", arrayOf("30 minutos", "1 hora", "3 horas", "6 horas"), mins.indexOf(Repo.backgroundMin)) {
                        Repo.backgroundMin = mins[it]
                        Work.schedule(this)
                    }
                }
                6 -> showSources()
                7 -> {
                    Repo.markSeen(System.currentTimeMillis())
                    rebuild(true)
                }
                8 -> about()
                9 -> checkUpdate(true)
                10 -> markAllRead()
                11 -> translateNow()
            }
            true
        }
        m.show()
    }

    private fun choose(title: String, names: Array<String>, current: Int, onPick: (Int) -> Unit) {
        AlertDialog.Builder(this).setTitle(title)
            .setSingleChoiceItems(names, current) { d, which ->
                onPick(which)
                d.dismiss()
            }
            .setNegativeButton("Cancelar", null).show()
    }

    private fun showSources() {
        val srcs = Repo.sources.sortedWith(compareBy<Source>({ if (it.lang == "es") 0 else 1 }, { it.name.lowercase(Locale.ROOT) }))
        val names = Array(srcs.size) { i ->
            val s = srcs[i]
            val st = if (!s.enabled) "desactivada" else if (s.count >= 0) "${s.count} noticias" else s.status
            "${s.name}  ·  ${if (s.lang == "es") "ES" else "EN"}  ·  $st"
        }
        val checked = BooleanArray(srcs.size) { srcs[it].enabled }
        AlertDialog.Builder(this).setTitle("Fuentes de noticias (${srcs.size})")
            .setMultiChoiceItems(names, checked) { _, which, isChecked -> checked[which] = isChecked }
            .setPositiveButton("Guardar") { _, _ ->
                var changed = false
                for (i in srcs.indices) if (srcs[i].enabled != checked[i]) {
                    srcs[i].enabled = checked[i]
                    changed = true
                }
                if (changed) {
                    Repo.saveDisabled()
                    startRefresh()
                }
            }
            .setNegativeButton("Cancelar", null).show()
    }

    private fun about() {
        val v = try {
            packageManager.getPackageInfo(packageName, 0).versionName ?: ""
        } catch (e: Exception) {
            ""
        }
        AlertDialog.Builder(this).setTitle("Noticias Tech $v")
            .setMessage(
                "Reúne los titulares de ${Repo.sources.size} fuentes de tecnología (RSS públicos) y los juegos gratis de Epic Games, Steam y otras tiendas.\n\n" +
                    "Al tocar una noticia se abre en el navegador, en el sitio original. Las noticias en inglés se traducen en el propio teléfono (la primera vez baja los idiomas, unos 30 MB); mientras tanto, con el traductor web de Google.\n\n" +
                    "Traductor ahora: ${Repo.trState()}.\nPor traducir: ${Repo.pendingTranslation()} títulos y ${Repo.pendingSummaries()} resúmenes.\n\n" +
                    "Es la misma app que la versión de Windows; cada una consulta las fuentes por su cuenta.\n\nSe actualiza sola: busca versiones nuevas al abrirla y en segundo plano."
            )
            .setPositiveButton("Cerrar", null).show()
    }

    private fun checkUpdate(manual: Boolean) {
        if (manual) Toast.makeText(this, "Buscando actualización…", Toast.LENGTH_SHORT).show()
        val app = applicationContext
        Thread {
            val msg = Updater.checkBlocking(app, manual)
            ui.post {
                if (manual && msg.isNotEmpty()) Toast.makeText(app, msg, Toast.LENGTH_LONG).show()
                updateStatus()
            }
        }.start()
    }

    // ------------------------------------------------------------ datos
    private fun startRefresh() {
        if (Repo.refreshing.get()) {
            swipe.isRefreshing = true
            return
        }
        swipe.isRefreshing = true
        progress = "Consultando las fuentes…"
        updateStatus()
        Thread {
            Repo.refreshBlocking { done, total ->
                ui.post {
                    progress = "Consultando fuentes… $done de $total"
                    updateStatus()
                }
            }
            ui.post {
                progress = null
                swipe.isRefreshing = false
                rebuild(true)
            }
            Repo.ensureTranslating()
        }.start()
    }

    private fun dayName(ms: Long): String {
        val c = Calendar.getInstance()
        val today = c.get(Calendar.YEAR) * 1000 + c.get(Calendar.DAY_OF_YEAR)
        c.timeInMillis = ms
        val day = c.get(Calendar.YEAR) * 1000 + c.get(Calendar.DAY_OF_YEAR)
        if (day == today) return "Hoy"
        val y = Calendar.getInstance()
        y.add(Calendar.DAY_OF_YEAR, -1)
        if (day == y.get(Calendar.YEAR) * 1000 + y.get(Calendar.DAY_OF_YEAR)) return "Ayer"
        val s = SimpleDateFormat("EEEE d 'de' MMMM", Locale("es", "ES")).format(Date(ms))
        return s.substring(0, 1).uppercase(Locale("es", "ES")) + s.substring(1)
    }


    /** Las noticias que se ven ahora mismo (seccion, idioma y busqueda actuales). */
    private var shown: List<Article> = emptyList()

    private fun markAllRead() {
        val n = Repo.markAllRead(shown)
        Toast.makeText(this, if (n == 0) "No había noticias sin leer aquí" else if (n == 1) "1 noticia marcada como leída" else "$n noticias marcadas como leídas", Toast.LENGTH_SHORT).show()
        rebuild(true)
    }

    private fun rebuild(keepScroll: Boolean) {
        val all = Repo.snapshot()
        val lang = "todos"   // ya no se filtra por idioma: se muestran todas y las de ingles se traducen
        val words = query.split(' ').filter { it.isNotEmpty() }
        val counts = HashMap<String, Int>()
        val show = ArrayList<Article>()
        for (a in all) {
            if (lang != "todos" && a.lg != lang) continue
            if (words.isNotEmpty()) {
                var n = a.n
                if (n == null) {
                    n = Txt.norm(a.t + " " + a.s + " " + a.src + " " + (a.te ?: "") + " " + (a.se ?: ""))
                    a.n = n
                }
                val hay: String = n
                if (!words.all { hay.contains(it) }) continue
            }
            val isNew = Repo.isNew(a)
            counts[Cats.TODAS] = (counts[Cats.TODAS] ?: 0) + 1
            if (isNew) counts[Cats.NUEVAS] = (counts[Cats.NUEVAS] ?: 0) + 1
            counts[a.c] = (counts[a.c] ?: 0) + 1
            if (cat == Cats.TODAS || (cat == Cats.NUEVAS && isNew) || a.c == cat) show.add(a)
        }
        show.sortWith(compareByDescending<Article> { it.d }.thenBy { it.k })
        shown = show

        val rows = ArrayList<Any>(show.size + 8)
        var last: String? = null
        var headerIndex = -1
        var n = 0
        for (a in show) {
            val day = dayName(a.d)
            if (day != last) {
                if (headerIndex >= 0) rows[headerIndex] = "$last   ·   $n " + (if (n == 1) "noticia" else "noticias")
                headerIndex = rows.size
                rows.add(day)
                last = day
                n = 0
            }
            rows.add(a)
            n++
        }
        if (headerIndex >= 0) rows[headerIndex] = "$last   ·   $n " + (if (n == 1) "noticia" else "noticias")

        for ((name, chip) in chips) {
            val sel = name == cat
            val c = counts[name] ?: 0
            val sb = SpannableStringBuilder("●  ")
            sb.setSpan(ForegroundColorSpan(Cats.color(name)), 0, 1, Spanned.SPAN_EXCLUSIVE_EXCLUSIVE)
            sb.append(name)
            val from = sb.length
            sb.append("  $c")
            sb.setSpan(ForegroundColorSpan(Col.FAINT), from, sb.length, Spanned.SPAN_EXCLUSIVE_EXCLUSIVE)
            chip.text = sb
            chip.setTextColor(if (sel) Col.TEXT else Col.DIM)
            chip.background = if (sel) round(Col.CARD_SEL, 18, Col.ACCENT) else round(Col.CARD, 18)
        }

        empty.text = when {
            rows.isNotEmpty() -> ""
            Repo.refreshing.get() && all.isEmpty() -> "Consultando las fuentes por primera vez…"
            words.isNotEmpty() -> "No hay noticias que coincidan con la búsqueda."
            cat == Cats.NUEVAS -> "No hay noticias nuevas desde la última vez."
            all.isEmpty() -> "Sin noticias todavía. Revisa la conexión a internet y desliza hacia abajo para actualizar."
            else -> "No hay noticias en esta sección."
        }
        adapter.rows = rows
        adapter.notifyDataSetChanged()
        if (!keepScroll) list.scrollToPosition(0)
        updateStatus()
    }

    private fun updateStatus() {
        val p = progress
        if (p != null && Repo.refreshing.get()) {
            status.text = p
            return
        }
        val sb = StringBuilder()
        val upd = Updater.note
        if (upd != null) sb.append(upd).append("  ·  ")
        if (Repo.lastRefresh == 0L) sb.append("Sin actualizar todavía")
        else sb.append("Actualizado ").append(Txt.ago(Repo.lastRefresh))
        if (Repo.okSources >= 0) sb.append("  ·  ").append(Repo.okSources).append(" de ").append(Repo.sources.count { it.enabled }).append(" fuentes")
        sb.append("  ·  ").append(Repo.count()).append(" noticias")
        if (Repo.translate) {
            val left = Repo.pendingTranslation()
            val leftS = Repo.pendingSummaries()
            if (left > 0 || leftS > 0) {
                sb.append("  ·  por traducir: ")
                if (left > 0) sb.append(left).append(if (left == 1) " título" else " títulos")
                if (left > 0 && leftS > 0) sb.append(" y ")
                if (leftS > 0) sb.append(leftS).append(if (leftS == 1) " resumen" else " resúmenes")
                val err = Repo.trNote()
                if (err != null) sb.append(" (").append(err).append(")")
            }
        }
        status.text = sb.toString()
    }

    private fun openArticle(a: Article) {
        if (!Net.isHttp(a.l)) return
        Repo.markRead(a, true)
        try {
            startActivity(Intent(Intent.ACTION_VIEW, Uri.parse(a.l)))
        } catch (e: Exception) {
            Toast.makeText(this, "No se encontró un navegador para abrir la noticia", Toast.LENGTH_LONG).show()
        }
    }

    private fun articleMenu(a: Article) {
        val opts = arrayOf("Abrir en el navegador", "Compartir", "Copiar enlace", if (Repo.isRead(a)) "Marcar como no leída" else "Marcar como leída")
        AlertDialog.Builder(this).setTitle(Repo.title(a)).setItems(opts) { _, which ->
            when (which) {
                0 -> openArticle(a)
                1 -> {
                    val i = Intent(Intent.ACTION_SEND)
                    i.type = "text/plain"
                    i.putExtra(Intent.EXTRA_TEXT, Repo.title(a) + "\n" + a.l)
                    startActivity(Intent.createChooser(i, "Compartir noticia"))
                }
                2 -> {
                    val cm = getSystemService(Context.CLIPBOARD_SERVICE) as ClipboardManager
                    cm.setPrimaryClip(ClipData.newPlainText("Enlace", a.l))
                    Toast.makeText(this, "Enlace copiado", Toast.LENGTH_SHORT).show()
                }
                3 -> Repo.markRead(a, !Repo.isRead(a))
            }
            adapter.notifyDataSetChanged()
        }.show()
    }

    // ------------------------------------------------------------ lista
    private class HeaderHolder(val text: TextView) : RecyclerView.ViewHolder(text)

    private class CardHolder(
        root: View, val image: ImageView, val initials: TextView, val meta: TextView, val title: TextView, val summary: TextView, val mark: View
    ) : RecyclerView.ViewHolder(root)

    private inner class NewsAdapter : RecyclerView.Adapter<RecyclerView.ViewHolder>() {
        var rows: List<Any> = emptyList()

        override fun getItemCount(): Int = rows.size
        override fun getItemViewType(position: Int): Int = if (rows[position] is Article) 1 else 0

        override fun onCreateViewHolder(parent: ViewGroup, viewType: Int): RecyclerView.ViewHolder {
            if (viewType == 0) {
                val t = label("", 13.5f, Col.DIM, true)
                t.setPadding(dp(16), dp(14), dp(16), dp(6))
                t.layoutParams = RecyclerView.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.WRAP_CONTENT)
                return HeaderHolder(t)
            }
            val card = LinearLayout(this@MainActivity)
            card.orientation = LinearLayout.HORIZONTAL
            card.background = round(Col.CARD, 12)
            card.setPadding(0, dp(10), dp(12), dp(10))
            val clp = RecyclerView.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.WRAP_CONTENT)
            clp.setMargins(dp(10), dp(4), dp(10), dp(4))
            card.layoutParams = clp

            val mark = View(this@MainActivity)
            val mlp = LinearLayout.LayoutParams(dp(4), ViewGroup.LayoutParams.MATCH_PARENT)
            mlp.setMargins(0, dp(4), dp(8), dp(4))
            card.addView(mark, mlp)

            val thumb = FrameLayout(this@MainActivity)
            thumb.background = round(Col.SIDE, 8)
            thumb.clipToOutline = true
            val initials = label("", 12f, Col.FAINT, true)
            initials.maxLines = 3
            initials.ellipsize = android.text.TextUtils.TruncateAt.END
            initials.setPadding(dp(6), dp(4), dp(6), dp(4))
            initials.gravity = Gravity.CENTER
            thumb.addView(initials, FrameLayout.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.MATCH_PARENT))
            val image = ImageView(this@MainActivity)
            image.scaleType = ImageView.ScaleType.CENTER_CROP
            thumb.addView(image, FrameLayout.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.MATCH_PARENT))
            card.addView(thumb, LinearLayout.LayoutParams(dp(104), dp(78)))

            val col = LinearLayout(this@MainActivity)
            col.orientation = LinearLayout.VERTICAL
            val colLp = LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WRAP_CONTENT, 1f)
            colLp.leftMargin = dp(12)
            val meta = label("", 11.5f, Col.FAINT)
            meta.setSingleLine(true)
            meta.ellipsize = TextUtils.TruncateAt.END
            val title = label("", 15f, Col.TEXT, true)
            title.maxLines = 3
            title.ellipsize = TextUtils.TruncateAt.END
            title.setPadding(0, dp(2), 0, 0)
            val summary = label("", 12.5f, Col.DIM)
            summary.maxLines = 2
            summary.ellipsize = TextUtils.TruncateAt.END
            summary.setPadding(0, dp(3), 0, 0)
            col.addView(meta)
            col.addView(title)
            col.addView(summary)
            card.addView(col, colLp)
            return CardHolder(card, image, initials, meta, title, summary, mark)
        }

        private fun initials(s: String): String {
            val sb = StringBuilder()
            for (w in s.split(' ', '.', '(', ')', '-', ':')) {
                if (w.isNotEmpty() && w[0].isLetterOrDigit()) sb.append(w[0].uppercaseChar())
                if (sb.length == 2) break
            }
            return sb.toString()
        }

        override fun onBindViewHolder(holder: RecyclerView.ViewHolder, position: Int) {
            val row = rows[position]
            if (holder is HeaderHolder) {
                holder.text.text = row as String
                return
            }
            val h = holder as CardHolder
            val a = row as Article
            val read = Repo.isRead(a)
            val isNew = Repo.isNew(a)
            val cc = Cats.color(a.c)

            val sb = SpannableStringBuilder(a.src)
            sb.setSpan(ForegroundColorSpan(if (read) Col.DIM else Col.TEXT), 0, sb.length, Spanned.SPAN_EXCLUSIVE_EXCLUSIVE)
            sb.append("  ·  ").append(Txt.ago(a.d)).append("  ·  ")
            val from = sb.length
            sb.append(a.c)
            sb.setSpan(ForegroundColorSpan(cc), from, sb.length, Spanned.SPAN_EXCLUSIVE_EXCLUSIVE)
            if (a.lg == "en") sb.append(if (Repo.isTranslated(a)) "  ·  traducida" else "  ·  EN")
            h.meta.text = sb

            h.title.text = Repo.title(a)
            h.title.setTextColor(if (read) Col.DIM else Col.TEXT)
            val sum = Repo.summary(a)
            h.summary.text = sum
            h.summary.visibility = if (sum.isEmpty()) View.GONE else View.VISIBLE
            h.summary.setTextColor(if (read) Col.FAINT else Col.DIM)
            h.mark.background = if (isNew) round(Cats.color(Cats.NUEVAS), 2) else null
            // Sin imagen: recuadro con el color de la seccion y el nombre de la fuente (pedido del usuario)
            h.initials.text = a.src
            h.initials.setTextColor(mix(cc, 0xFFFFFFFF.toInt(), 0.62f))
            val ph = GradientDrawable(GradientDrawable.Orientation.TL_BR, intArrayOf(mix(Col.SIDE, cc, 0.40f), mix(Col.SIDE, cc, 0.12f)))
            h.initials.background = ph
            Thumbs.loadFor(a, h.image, dp(104), dp(78))

            h.itemView.setOnClickListener {
                openArticle(a)
                val pos = h.bindingAdapterPosition
                if (pos >= 0) notifyItemChanged(pos)
            }
            h.itemView.setOnLongClickListener {
                articleMenu(a)
                true
            }
        }
    }
}
