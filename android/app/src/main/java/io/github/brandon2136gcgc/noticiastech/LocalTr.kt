package io.github.brandon2136gcgc.noticiastech

import com.google.android.gms.tasks.Tasks
import com.google.mlkit.common.model.DownloadConditions
import com.google.mlkit.nl.translate.TranslateLanguage
import com.google.mlkit.nl.translate.Translation
import com.google.mlkit.nl.translate.Translator
import com.google.mlkit.nl.translate.TranslatorOptions
import java.util.concurrent.TimeUnit
import java.util.concurrent.atomic.AtomicBoolean

// ---------------------------------------------------------------- traductor dentro del telefono (ML Kit)
// Traduce en el propio telefono, sin limites y sin conexion. La primera vez descarga los modelos de idioma
// (unos 30 MB, con wifi o con datos); mientras llegan, Repo sigue usando el traductor web.
// Todo se llama desde hilos de fondo (Tasks.await no puede usarse en el hilo principal).
object LocalTr {
    @Volatile private var ok = false
    private val downloading = AtomicBoolean(false)
    private var client: Translator? = null

    /** Por que no se pudo preparar el traductor del telefono la ultima vez (null = sin fallo). */
    @Volatile var lastError: String? = null

    /** true si los modelos ya estan en el telefono y se traduce sin conexion. */
    val isReady: Boolean get() = ok

    /** true mientras se bajan los modelos de idioma. */
    val isDownloading: Boolean get() = downloading.get()

    private fun translator(): Translator = synchronized(this) {
        var c = client
        if (c == null) {
            val opts = TranslatorOptions.Builder()
                .setSourceLanguage(TranslateLanguage.ENGLISH)
                .setTargetLanguage(TranslateLanguage.SPANISH)
                .build()
            c = Translation.getClient(opts)
            client = c
        }
        c
    }

    /** true si ya se puede traducir en el telefono. Si faltan los modelos, deja su descarga en marcha y devuelve false. */
    fun ready(): Boolean {
        if (ok) return true
        if (downloading.get()) return false
        return try {
            val task = translator().downloadModelIfNeeded(DownloadConditions.Builder().build())
            downloading.set(true)
            task.addOnSuccessListener {
                ok = true
                lastError = null
                downloading.set(false)
                Repo.ensureTranslating()   // los modelos acaban de llegar: traducir ya, sin esperar a la proxima actualizacion
            }.addOnFailureListener {
                lastError = it.message ?: it.javaClass.simpleName
                downloading.set(false)
            }
            // Si los modelos ya estaban, termina enseguida; si no, sigue bajando en segundo plano
            Tasks.await(task, 8, TimeUnit.SECONDS)
            ok = true
            lastError = null
            downloading.set(false)
            true
        } catch (e: java.util.concurrent.TimeoutException) {
            false
        } catch (e: Throwable) {
            lastError = (e.cause ?: e).message ?: e.javaClass.simpleName
            downloading.set(false)
            false
        }
    }

    /** Se llama cuando traducir fallo: se vuelve a comprobar todo en el siguiente intento. */
    fun reset() {
        ok = false
    }

    fun translate(text: String): String = Tasks.await(translator().translate(text), 30, TimeUnit.SECONDS)
}
