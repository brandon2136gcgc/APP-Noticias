package io.github.brandon2136gcgc.noticiastech

import android.app.NotificationChannel
import android.app.NotificationManager
import android.app.PendingIntent
import android.content.Context
import android.content.Intent
import android.os.Build
import androidx.core.app.NotificationCompat
import androidx.work.Constraints
import androidx.work.ExistingPeriodicWorkPolicy
import androidx.work.NetworkType
import androidx.work.PeriodicWorkRequest
import androidx.work.WorkManager
import androidx.work.Worker
import androidx.work.WorkerParameters
import java.util.concurrent.TimeUnit

// ---------------------------------------------------------------- actualizacion en segundo plano
class RefreshWorker(ctx: Context, params: WorkerParameters) : Worker(ctx, params) {
    override fun doWork(): Result {
        try {
            Repo.init(applicationContext)
            val wasFirst = Repo.firstRun
            val fresh = Repo.refreshBlocking(null) ?: return Result.success()
            Repo.translateBlocking(240000L)
            Updater.checkBlocking(applicationContext, false)
            if (!wasFirst && !Repo.visible) Notifier.show(applicationContext, fresh)
        } catch (e: Throwable) {
            // se reintenta en el siguiente ciclo
        }
        return Result.success()
    }
}

object Work {
    private const val NAME = "actualizar-noticias"

    fun schedule(ctx: Context) {
        val wm = WorkManager.getInstance(ctx)
        if (!Repo.notifyNews && !Repo.notifyFree) {
            wm.cancelUniqueWork(NAME)
            return
        }
        val mins = maxOf(15, Repo.backgroundMin).toLong()
        val req = PeriodicWorkRequest.Builder(RefreshWorker::class.java, mins, TimeUnit.MINUTES)
            .setConstraints(Constraints.Builder().setRequiredNetworkType(NetworkType.CONNECTED).build())
            .build()
        wm.enqueueUniquePeriodicWork(NAME, ExistingPeriodicWorkPolicy.UPDATE, req)
    }
}

// ---------------------------------------------------------------- notificaciones
object Notifier {
    private const val CH_NEWS = "noticias"
    private const val CH_FREE = "juegos-gratis"
    private const val CH_UPD = "actualizaciones"

    fun channels(ctx: Context) {
        if (Build.VERSION.SDK_INT < 26) return
        val nm = ctx.getSystemService(Context.NOTIFICATION_SERVICE) as NotificationManager
        nm.createNotificationChannel(NotificationChannel(CH_NEWS, "Noticias nuevas", NotificationManager.IMPORTANCE_LOW))
        nm.createNotificationChannel(NotificationChannel(CH_FREE, "Juegos gratis", NotificationManager.IMPORTANCE_DEFAULT))
        nm.createNotificationChannel(NotificationChannel(CH_UPD, "Actualizaciones de la app", NotificationManager.IMPORTANCE_DEFAULT))
    }

    private fun open(ctx: Context, code: Int, cat: String?): PendingIntent {
        val i = Intent(ctx, MainActivity::class.java)
        i.flags = Intent.FLAG_ACTIVITY_NEW_TASK or Intent.FLAG_ACTIVITY_CLEAR_TOP or Intent.FLAG_ACTIVITY_SINGLE_TOP
        if (cat != null) i.putExtra("cat", cat)
        return PendingIntent.getActivity(ctx, code, i, PendingIntent.FLAG_UPDATE_CURRENT or PendingIntent.FLAG_IMMUTABLE)
    }

    fun show(ctx: Context, fresh: List<Article>) {
        if (fresh.isEmpty()) return
        channels(ctx)
        val nm = ctx.getSystemService(Context.NOTIFICATION_SERVICE) as NotificationManager
        try {
            val free = fresh.filter { it.c == Cats.GRATIS }.sortedByDescending { it.d }
            if (Repo.notifyFree && free.isNotEmpty()) {
                val style = NotificationCompat.InboxStyle()
                for (a in free.take(6)) style.addLine(Repo.title(a))
                val b = NotificationCompat.Builder(ctx, CH_FREE)
                    .setSmallIcon(R.drawable.ic_notif)
                    .setColor(Cats.color(Cats.GRATIS))
                    .setContentTitle(if (free.size == 1) "Juego gratis" else "${free.size} novedades de juegos gratis")
                    .setContentText(Repo.title(free[0]))
                    .setStyle(style)
                    .setAutoCancel(true)
                    .setContentIntent(open(ctx, 2, Cats.GRATIS))
                nm.notify(2, b.build())
            }
            val rest = fresh.filter { it.c != Cats.GRATIS }.sortedByDescending { it.d }
            if (Repo.notifyNews && rest.isNotEmpty()) {
                val style = NotificationCompat.InboxStyle()
                for (a in rest.take(6)) style.addLine(Repo.title(a))
                val b = NotificationCompat.Builder(ctx, CH_NEWS)
                    .setSmallIcon(R.drawable.ic_notif)
                    .setColor(Col.ACCENT)
                    .setContentTitle(if (rest.size == 1) "1 noticia nueva" else "${rest.size} noticias nuevas")
                    .setContentText(Repo.title(rest[0]))
                    .setStyle(style)
                    .setAutoCancel(true)
                    .setContentIntent(open(ctx, 1, Cats.NUEVAS))
                nm.notify(1, b.build())
            }
        } catch (e: SecurityException) {
            // el usuario no dio permiso de notificaciones
        }
    }
}

// Avisos de la actualizacion automatica de la app
fun Notifier.updateReady(ctx: Context, confirm: Intent, ver: String) {
    try {
        channels(ctx)
        val pi = PendingIntent.getActivity(ctx, 3, confirm, PendingIntent.FLAG_UPDATE_CURRENT or PendingIntent.FLAG_IMMUTABLE)
        val b = NotificationCompat.Builder(ctx, "actualizaciones")
            .setSmallIcon(R.drawable.ic_notif)
            .setColor(Col.ACCENT)
            .setContentTitle("Noticias Tech $ver lista para instalar")
            .setContentText("Toca para confirmar la actualización.")
            .setAutoCancel(true)
            .setContentIntent(pi)
        (ctx.getSystemService(Context.NOTIFICATION_SERVICE) as NotificationManager).notify(3, b.build())
    } catch (e: Exception) {
        // sin permiso de notificaciones: se vera al abrir la app
    }
}

fun Notifier.updated(ctx: Context, ver: String) {
    try {
        channels(ctx)
        val i = Intent(ctx, MainActivity::class.java)
        i.flags = Intent.FLAG_ACTIVITY_NEW_TASK or Intent.FLAG_ACTIVITY_CLEAR_TOP
        val pi = PendingIntent.getActivity(ctx, 4, i, PendingIntent.FLAG_UPDATE_CURRENT or PendingIntent.FLAG_IMMUTABLE)
        val b = NotificationCompat.Builder(ctx, "actualizaciones")
            .setSmallIcon(R.drawable.ic_notif)
            .setColor(Col.ACCENT)
            .setContentTitle("Noticias Tech se actualizó")
            .setContentText("Ya tienes la versión $ver.")
            .setAutoCancel(true)
            .setContentIntent(pi)
        val nm = ctx.getSystemService(Context.NOTIFICATION_SERVICE) as NotificationManager
        nm.cancel(3)
        nm.notify(4, b.build())
    } catch (e: Exception) {
        // sin permiso de notificaciones
    }
}
