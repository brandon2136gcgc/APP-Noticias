package io.github.brandon2136gcgc.noticiastech

import android.app.PendingIntent
import android.content.BroadcastReceiver
import android.content.Context
import android.content.Intent
import android.content.pm.PackageInstaller
import android.os.Build
import java.security.MessageDigest
import java.util.concurrent.atomic.AtomicBoolean

// ---------------------------------------------------------------- actualizacion automatica
// Lee versiones/android/ultima-version.txt del repositorio, descarga el APK nuevo, comprueba su SHA-256
// y lo entrega al instalador de Android. Android solo lo acepta si esta firmado con la misma llave.
// Desde Android 12, cuando la app ya se actualizo a si misma una vez, las siguientes se instalan sin preguntar.
object Updater {
    private const val BASE = "https://raw.githubusercontent.com/brandon2136gcgc/APP-Noticias/main/versiones/android/"
    private const val HOUR = 3600000L
    private val reFile = Regex("^NoticiasTech-v[0-9.]+\\.apk$")
    private val reSha = Regex("^[0-9a-fA-F]{64}$")
    private val busy = AtomicBoolean(false)

    /** Texto para la barra de estado mientras hay una actualizacion en curso (o su error). */
    @Volatile var note: String? = null

    fun current(ctx: Context): String = try {
        ctx.packageManager.getPackageInfo(ctx.packageName, 0).versionName ?: "0"
    } catch (e: Exception) {
        "0"
    }

    private fun newer(a: String, b: String): Boolean {
        val x = a.split('.')
        val y = b.split('.')
        for (i in 0 until maxOf(x.size, y.size)) {
            val p = x.getOrNull(i)?.toIntOrNull() ?: 0
            val q = y.getOrNull(i)?.toIntOrNull() ?: 0
            if (p != q) return p > q
        }
        return false
    }

    /** Busca e instala. manual = lo pidio el usuario (sin esperas entre intentos). Devuelve un texto para mostrar. */
    fun checkBlocking(ctx: Context, manual: Boolean): String {
        if (!busy.compareAndSet(false, true)) return "Ya se está buscando una actualización."
        try {
            val prefs = ctx.getSharedPreferences("actualizacion", Context.MODE_PRIVATE)
            val now = System.currentTimeMillis()
            if (!manual && now - prefs.getLong("revisado", 0L) < 3 * HOUR) return ""
            val txt = String(Net.get(BASE + "ultima-version.txt", 8192, 15000, "text/plain, */*"), Charsets.UTF_8)
            prefs.edit().putLong("revisado", now).apply()
            val map = HashMap<String, String>()
            for (line in txt.lines()) {
                val i = line.indexOf('=')
                if (i > 0) map[line.substring(0, i).trim()] = line.substring(i + 1).trim()
            }
            val ver = map["version"] ?: return "No se pudo leer la versión publicada."
            val cur = current(ctx)
            if (!newer(ver, cur)) return "Ya tienes la última versión ($cur)."
            val file = map["file"] ?: ""
            val sha = map["sha256"] ?: ""
            if (!reFile.matches(file) || !reSha.matches(sha)) return "Los datos de la versión $ver no son válidos."
            if (!manual && prefs.getString("intentada", "") == ver && now - prefs.getLong("intentadaEn", 0L) < 12 * HOUR) return ""
            prefs.edit().putString("intentada", ver).putLong("intentadaEn", now).apply()

            note = "Descargando la versión $ver…"
            val data = Net.get(BASE + file, 80 * 1024 * 1024, 60000, "*/*")
            val hash = MessageDigest.getInstance("SHA-256").digest(data).joinToString("") { "%02x".format(it) }
            if (!hash.equals(sha, ignoreCase = true)) {
                note = null
                // Suele ser la cache de GitHub (5 minutos): se permite reintentar pronto
                prefs.edit().putLong("intentadaEn", 0L).putLong("revisado", now - 3 * HOUR + 10 * 60000L).apply()
                return "La descarga de la versión $ver no coincide con su huella; se reintentará en unos minutos."
            }
            install(ctx, data, ver)
            note = "Instalando la versión $ver…"
            return "Instalando la versión $ver…"
        } catch (e: Throwable) {
            note = null
            return "No se pudo buscar la actualización: " + Net.explain(e)
        } finally {
            busy.set(false)
        }
    }

    private fun install(ctx: Context, data: ByteArray, ver: String) {
        val pi = ctx.packageManager.packageInstaller
        val params = PackageInstaller.SessionParams(PackageInstaller.SessionParams.MODE_FULL_INSTALL)
        params.setAppPackageName(ctx.packageName)
        if (Build.VERSION.SDK_INT >= 31) params.setRequireUserAction(PackageInstaller.SessionParams.USER_ACTION_NOT_REQUIRED)
        val id = pi.createSession(params)
        val session = pi.openSession(id)
        try {
            session.openWrite("NoticiasTech.apk", 0, data.size.toLong()).use { out ->
                out.write(data)
                session.fsync(out)
            }
            val i = Intent(ctx, UpdateReceiver::class.java)
            i.action = UpdateReceiver.ACTION
            i.putExtra("ver", ver)
            val flags = PendingIntent.FLAG_UPDATE_CURRENT or (if (Build.VERSION.SDK_INT >= 31) PendingIntent.FLAG_MUTABLE else 0)
            session.commit(PendingIntent.getBroadcast(ctx, id, i, flags).intentSender)
        } finally {
            session.close()
        }
    }
}

class UpdateReceiver : BroadcastReceiver() {
    companion object {
        const val ACTION = "io.github.brandon2136gcgc.noticiastech.ACTUALIZACION"
    }

    override fun onReceive(ctx: Context, intent: Intent) {
        try {
            if (intent.action == Intent.ACTION_MY_PACKAGE_REPLACED) {
                Updater.note = null
                Notifier.updated(ctx, Updater.current(ctx))
                return
            }
            if (intent.action != ACTION) return
            val ver = intent.getStringExtra("ver") ?: ""
            when (intent.getIntExtra(PackageInstaller.EXTRA_STATUS, PackageInstaller.STATUS_FAILURE)) {
                PackageInstaller.STATUS_PENDING_USER_ACTION -> {
                    // Android pide una confirmacion (pasa la primera vez, o en versiones anteriores a Android 12)
                    val confirm: Intent? = if (Build.VERSION.SDK_INT >= 33) intent.getParcelableExtra(Intent.EXTRA_INTENT, Intent::class.java)
                    else @Suppress("DEPRECATION") intent.getParcelableExtra(Intent.EXTRA_INTENT)
                    if (confirm == null) return
                    confirm.addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)
                    Updater.note = "Versión $ver lista: confirma la instalación"
                    var shown = false
                    if (Repo.visible) {
                        try {
                            ctx.startActivity(confirm)
                            shown = true
                        } catch (e: Exception) {
                            shown = false
                        }
                    }
                    if (!shown) Notifier.updateReady(ctx, confirm, ver)
                }
                PackageInstaller.STATUS_SUCCESS -> Updater.note = null
                else -> {
                    val msg = intent.getStringExtra(PackageInstaller.EXTRA_STATUS_MESSAGE) ?: "motivo desconocido"
                    Updater.note = "No se pudo instalar la versión $ver ($msg)"
                }
            }
        } catch (e: Throwable) {
            // nunca tumbar la app por un aviso del instalador
        }
    }
}
