# Historial de versiones

## v1.26 — 2026-12-27
- Android: se quita "Marcar todo como visto" del menú; la sección "Nuevas" se vacía sola al salir de la app.
- Windows: sin cambios de funcionamiento; solo sube de versión para coincidir.

## v1.25 — 2026-12-27
- Android: se quita "Marcar todas como leídas" del menú; lo hace el botón de doble visto de la barra superior.
- Windows: sin cambios de funcionamiento; solo sube de versión para coincidir.

## v1.24 — 2026-12-27
- Android: se quita "Traducir ahora" del menú; lo hace el botón "Traducir" de la barra superior.
- Windows: sin cambios de funcionamiento; solo sube de versión para coincidir.

## v1.23 — 2026-12-27
- **Android: el botón de recargar de la barra superior pasa a ser "Traducir".** Para recargar basta deslizar hacia abajo; el botón nuevo fuerza la traducción de lo que siga en inglés.
- Windows: sin cambios de funcionamiento; solo sube de versión para coincidir.

## v1.22 — 2026-12-27
- **Se quitan 15 fuentes** (Windows y Android) tras revisar las 142: no entregaban nada o fallaban (FayerWayer, MuySeguridad, GSMArena, Hacker News), repetían a otra fuente (The Verge AI, TechCrunch AI, Ars Technica espacio), publicaban 1 o 2 noticias en 5 días (La Vanguardia Tecnología, ZDNet, Steam noticias, OMG! Ubuntu) o eran generalistas en inglés (Forbes Innovation, CNBC Technology, Mashable Tech, The New York Times Technology).
- Se conserva SpaceX y Starlink (Teslarati) a pedido, aunque publique poco.

## v1.21 — 2026-12-27
- **Sección nueva "TV y audio"** (después de IA) en Windows y Android: televisores OLED/QLED, barras de sonido, parlantes, audífonos, proyectores y cine en casa. Las noticias de las demás fuentes que traten de eso también caen ahí.
- 10 fuentes nuevas, comprobadas: Xataka Smart Home y AVPasión (español); FlatpanelsHD, What Hi-Fi?, SoundGuys, Digital Trends (cine en casa), TechRadar (televisores y audio), eCoustics y OLED-Info (inglés).
- Windows: se quita del menú la opción "Traductor de Azure".

## v1.20 — 2026-12-27
- **Android: el traductor del teléfono ya no espera al wifi.** Los idiomas (unos 30 MB, una sola vez) se bajan también con datos móviles; antes, sin wifi, el teléfono se quedaba con el traductor web de Google, que es el que corta.
- En cuanto terminan de bajar, la app traduce lo pendiente sin esperar a la siguiente actualización.
- Si el traductor del teléfono no se puede preparar, la barra de estado dice el motivo. "Acerca de" muestra qué traductor se está usando y cuántos títulos y resúmenes faltan.
- La barra de estado cuenta también los resúmenes sin traducir, no solo los títulos.
- Windows: sin cambios de funcionamiento; solo sube de versión para coincidir.

## v1.19 — 2026-12-27
- **Windows: traductor oficial de Azure con clave propia (opcional).** Google rechazó el traductor gratuito en esta red durante más de 2 horas y media (`traductor.log`, 15:18 a 17:50). En el menú, "Traductor de Azure (clave propia)…" permite pegar la clave y la región del recurso Translator; la app la prueba, la guarda cifrada para la cuenta de Windows (nunca en el repositorio) y desde entonces traduce con Azure.
- Para no pasar del plan gratuito (2 millones de caracteres al mes) la app lleva su propia cuenta: los títulos se traducen siempre y los resúmenes se reparten por días. Lo que Azure no haga lo intenta Google con su cupo por hora.
- Sin clave todo sigue como antes.
- Android: sin cambios de funcionamiento (traduce en el propio teléfono); solo sube de versión para coincidir.

## v1.18 — 2026-12-27
- **Windows: el traductor se dosifica para que lo recién llegado no se quede en inglés.** Medido en `traductor.log`: Google aceptó 110 peticiones seguidas (2.792 textos) y después rechazó todo durante más de 10 minutos, también las noticias nuevas. Ahora la app se limita sola a 50 peticiones por hora y lo antiguo (más de 24 h) solo puede gastar 30, así siempre queda cupo para lo que acaba de llegar.
- Cuando se acaba la tanda, la barra de estado dice a qué hora sigue.
- El botón "Traducir" ya no insiste si Google acaba de rechazar (espera 3 minutos entre intentos): insistir alargaba el corte.
- Android: sin cambios de funcionamiento; solo sube de versión para coincidir.

## v1.17 — 2026-12-27
- **Noticias sin imagen:** en lugar del recuadro gris con dos letras, ahora se muestra un recuadro con el color de la sección y el nombre completo de la fuente (Windows y Android).
- Phoronix seguirá sin imagen: su web rechaza a la app con un filtro anti-bots y no se esquiva.
- Interno: con la variable `NOTICIASTECH_DATOS` la copia de prueba puede abrirse junto a la app instalada.

## v1.16 — 2026-12-19
- **Las apps guardan las noticias de los últimos 5 días** (antes 7) y van borrando solas las más antiguas, en Windows y en Android.

## v1.15 — 2026-12-19
- **Windows: los resúmenes en inglés por fin entran en la cola de traducción con prioridad.** Antes se traducían todos los títulos y después los resúmenes; como Google corta el traductor (HTTP 429) antes de terminar los títulos, no se había traducido ni un solo resumen. Ahora las noticias de las últimas 24 horas se traducen completas (título y resumen juntos), después los títulos antiguos y al final los resúmenes antiguos.
- El traductor gasta menos peticiones: si Google devuelve las líneas mal partidas se repite con medio lote en vez de ir noticia por noticia.
- La barra de estado dice cuántos títulos y cuántos resúmenes faltan (antes solo contaba títulos).
- Nuevo registro `traductor.log` en la carpeta de datos (cuántas peticiones aguantó Google y con qué código cortó) y diagnóstico `NoticiasTech.exe /probar-traductor informe.txt`.
- Sigue dependiendo del traductor web de Google: mientras Google tenga limitada la red, lo nuevo llega en inglés hasta que levante el límite.
- Android: sin cambios de funcionamiento (traduce en el propio teléfono); solo sube de versión para coincidir.

## v1.14 — 2026-12-19
- **Al abrir, la app empieza en "Nuevas"** (antes en "Todas"). Solo la primera vez tras instalar empieza en "Todas", porque aún no hay nada nuevo que mostrar.
- **Menos noticias con el recuadro gris.** Eran dos causas: fuentes cuyo RSS no trae imagen (un 14 % de las noticias) e imágenes en formato WebP que la app de Windows no sabía leer (otro 10 %).
- Cuando una noticia llega sin imagen, la app la busca en la propia página de la noticia (la imagen que la web declara para compartir). En la prueba funcionó en 24 de 30 fuentes; Phoronix, SecurityWeek, MarkTechPost, The New York Times y OpenAI no la entregan y Simon Willison no tiene.
- Windows: ahora lee WebP con los codecs de imagen de Windows.
- Android: al volver a la app tras 20 minutos, "Nuevas" se renueva siempre con lo que llegó desde que la dejaste.
- Diagnóstico nuevo en Windows: `NoticiasTech.exe /probar-imagenes informe.txt`.

## v1.13 — 2026-12-19
- **Botón "Traducir"** en la barra superior de Windows (en Android: menú → "Traducir ahora"). Fuerza la traducción al momento de todo lo que siga en inglés, sin esperar a la pausa que la app hace cuando Google limita el traductor.
- **Se quita el filtro de idioma** (Todas / Español / Inglés): ahora se muestran siempre todas las noticias y las que están en inglés se traducen.
- Tras un límite de Google, la app reintenta antes: a los 5, 10, 20 y 40 minutos y como mucho cada hora (antes llegaba a esperar 4 horas, y por eso quedaban tantas noticias en inglés).

## v1.12 — 2026-12-10
- **Nueva sección "Oficial"** con los canales propios de los fabricantes: Samsung (Colombia, Latinoamérica, global y Mobile Press), Apple (Newsroom en español e inglés, y sus actualizaciones de software), Huawei, Google (blog oficial y de Latinoamérica, Android Developers, versiones de Chrome), Windows (blog oficial e Insider), Lenovo y Motorola, Nokia, NVIDIA, AMD, ASUS, Meta, Ubuntu, Raspberry Pi y NASA.
- Más medios conocidos: BBC (Mundo y Technology), The New York Times, CNBC, Forbes, Mashable, MakeUseOf, Electrek, y espacio (SpaceX y Starlink vía Teslarati, Space.com, SpaceNews, Ars Technica).
- Se quitan las fuentes que no aportaban: Una al Día, WeLiveSecurity, AI News y VentureBeat (sin noticias o con error), Krebs on Security, Islabit y Liliputing (1 o 2 noticias por semana) y Genbeta (IA) (repetía lo de Genbeta). Total: 132 fuentes.
- Nuevo orden de secciones: Nuevas, Todas, Juegos gratis, Videojuegos, Celulares, IA y luego el resto.
- Sin feed oficial utilizable (no se pudieron añadir): Xiaomi, Motorola (propio), Sony, LG, XPG/ADATA, SpaceX y Starlink.

## v1.11 — 2026-12-10
- **Android: el refresco ya no se queda esperando en las últimas fuentes.** Cuando solo quedan unas pocas por responder les da 6 segundos más y termina; si responden después, sus noticias entran igual.
- Android: GSMArena fallaba siempre y tardaba 25 segundos, porque al ver un navegador móvil redirigía su RSS en bucle. La app ya no se identifica como navegador móvil y corta cualquier redirección en bucle al instante.
- Windows: sin cambios de funcionamiento.

## v1.10 — 2026-12-10
- **Android: refrescar es más rápido.** La app ya no vuelve a bajar las fuentes que no han cambiado desde la última consulta (les pregunta primero), consulta más fuentes a la vez y espera menos a las que no responden.
- **Android: la traducción ya no espera a que termine la carga.** Las noticias se van traduciendo a medida que llegan.
- Windows: sin cambios de funcionamiento (allí una consulta completa tarda unos 8 segundos).

## v1.9 — 2026-12-07
- **Marcar todas como leídas**, en la barra superior de las dos apps. Marca las noticias que se ven en ese momento (la sección, el idioma y la búsqueda actuales); en "Todas" son todas. También vacía "Nuevas".
- Windows: botón "Marcar todas como leídas" junto a "Actualizar". Android: botón de doble visto en la barra y la misma opción en el menú.

## v1.8 — 2026-12-07
- **Android: traducción dentro del propio teléfono** (ML Kit de Google). No depende del traductor web ni de sus límites y funciona sin conexión. La primera vez baja los idiomas (unos 60 MB, solo con wifi); mientras llegan, sigue usando el traductor web.
- Android: el APK pesa más por el traductor y ahora es solo para teléfonos y tabletas ARM (prácticamente todos).
- Windows: sin cambios de funcionamiento (misma versión para mantener el número igual en las dos apps).

## v1.7 — 2026-12-07
- **Traducción: se arregla la causa de que las noticias siguieran en inglés.** El traductor gratuito de Google limita por red a quien le pide demasiado, y las dos apps le pedían título y resumen de todo a la vez y reintentaban cada minuto, con lo que el bloqueo no se levantaba nunca.
- Ahora se traducen primero solo los títulos (unas 8 veces menos texto) y los resúmenes después, despacio.
- Cuando Google limita la red, la app deja de insistir: espera 15 min, 30 min, 1 h… hasta 4 h entre intentos, y la barra de estado dice a qué hora reintenta.

## v1.6 — 2026-12-07
- **Actualización automática.** Las dos apps buscan solas la versión nueva en este repositorio, la descargan, comprueban su huella SHA-256 y se actualizan sin reinstalar. También hay "Buscar actualización de la app" en el menú.
- Android: descarga el APK nuevo y lo instala encima conservando noticias y ajustes. La primera vez Android pide una confirmación; desde Android 12, las siguientes se instalan sin preguntar (en versiones anteriores Android pide confirmar cada vez). Avisa con una notificación cuando termina.
- Windows: descarga el `.exe` nuevo y lo cambia cuando la ventana está oculta en la bandeja o al cerrar, sin interrumpir la lectura. La copia de la carpeta del proyecto no se actualiza sola (se compila a mano).
- Esta versión todavía hay que instalarla a mano una vez; de la v1.7 en adelante llegan solas.

## v1.5 — 2026-12-07
- **Android: la traducción ya no se queda a medias.** Antes solo arrancaba al terminar una actualización hecha desde la pantalla y, si se interrumpía o fallaba, muchas noticias quedaban en inglés. Ahora se reanuda sola al abrir la app y cada minuto mientras quede algo pendiente.
- Android: la barra de estado dice cuántas noticias faltan por traducir y, si el traductor falla, el motivo. El indicador de "actualizando" ya no se queda girando.
- Windows: si el traductor falla, reintenta cada minuto en lugar de esperar a la siguiente actualización.

## v1.4 — 2026-12-07
- **Instalador para Windows** (`Instalador-NoticiasTech-v1.4.exe`): un solo archivo para llevar la app a otros equipos. Instala sin permisos de administrador, crea accesos directos, aparece en "Aplicaciones instaladas" de Windows y actualiza una versión anterior conservando noticias y ajustes.
- Desinstalación desde Windows; pregunta antes de borrar las noticias guardadas y los ajustes.
- Desde esta versión, Windows y Android se publican siempre juntos y con el mismo número de versión.

## v1.3 — 2026-12-07
- **Primera versión para Android** (APK en `versiones/android`): mismas fuentes, secciones, buscador, traducción y tema oscuro que la app de Windows.
- En Android, además: avisos de juegos gratis y de noticias nuevas en segundo plano, compartir una noticia y deslizar hacia abajo para actualizar.
- La app de Windows no cambia (sigue en la v1.2).

## v1.2 — 2026-12-07
- Nueva sección **Juegos gratis**: juegos gratis de Epic Games (actuales y próximos, con fechas), regalos de Steam, GOG y otras tiendas (GamerPower y Free Games Finders) y las noticias de juegos gratis de 3DJuegos.
- Cualquier noticia cuyo titular hable de juegos gratis pasa a esa sección, venga de la fuente que venga.
- Más fuentes de videojuegos: Vida Extra, HobbyConsolas, IndieGameBundles, noticias de Steam, PlayStation Blog y Xbox Wire.

## v1.1 — 2026-12-07
- Traducción automática al español de las noticias en inglés (título y resumen). Se puede apagar en Opciones.
- El buscador encuentra tanto el texto original como el traducido.
- Primera versión publicada en este repositorio.

## v1.0 — 2026-12-07
- Versión inicial para Windows: 95 fuentes RSS (41 en español, 54 en inglés).
- Clasificación por tema: IA, Celulares, Hardware PC, Software, Videojuegos, Seguridad y General.
- Buscador, filtro por idioma, sección "Nuevas", miniaturas y tema oscuro.
- Actualización automática cada 15 min–3 h, inicio con Windows y avisos desde la bandeja.
