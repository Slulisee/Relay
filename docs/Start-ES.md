# Primeros pasos con Relay

Relay permite reproducir sonidos y cambiar tu voz. Para probarlo a solas basta con unos auriculares. Para enviar la mezcla al chat necesitas Voicemeeter Potato o un cable de audio virtual.

[Descarga para Windows 11 x64](https://github.com/Slulisee/Relay/releases/tag/v0.11.0) · [Manual en inglés](Handbook.md) · [Inicio](../README.md)

## Instalación

1. En **Assets**, descarga **RelaySetup.exe** y **SHA256SUMS.txt**. Esta versión preliminar no tiene firma digital. Abre PowerShell en la carpeta de descargas y compara el resultado de `Get-FileHash .\RelaySetup.exe` con la entrada del instalador en el archivo de comprobación.
2. Abre el instalador y elige **Instalar Relay**. Si prefieres la versión portátil, extrae todo el contenido de **Relay-Windows-x64.zip** y ejecuta **Relay.exe**. Ambas versiones usan la biblioteca de `%LOCALAPPDATA%\Relay`.
3. Pulsa el icono de ajustes arriba a la derecha y elige **Preferences → Appearance & language → Language → Español**. En **Preferencias → Diseño e idioma** también puedes ajustar el color, el tamaño de los pads y el movimiento. Para ahorrar memoria, Relay dibuja la interfaz sin la GPU de forma predeterminada. Para activar la aceleración gráfica, marca **Usar GPU al reiniciar**, cierra Relay desde el área de notificación y vuelve a abrirlo.

## Sincronizar sonidos cortos

En **Escenas → Nueva escena → Reloj de audio**, el motor de audio sincroniza los sonidos, los fundidos y las paradas. Pulsa una marca para editarla. En el campo de inicio, ↑ y ↓ mueven el sonido 1 ms. Con Mayús lo mueven 10 ms. Deja esta opción desactivada para archivos largos, cambios de voz y sonidos con tiempo de espera. [Ejemplo ilustrado](Scenes.md#keep-short-cues-in-time)

## Prueba con auriculares

En **Ajustes de audio → Audio Windows**, selecciona tu micrófono y elige los auriculares en **Monitor · A1**. Deja **Salida de emisión · B1** en **Sin salida · solo local**. Pulsa **Conectar** abajo. El icono de auriculares del pad «Glass ping» reproduce el sonido solo en el monitor. Pulsa **Activar local** para tocar los pads directamente.

## Enviar la mezcla al chat

| Configuración | En Relay | Micrófono en Discord, OBS o el juego |
|---|---|---|
| Voicemeeter Potato | Solo el micrófono de la entrada física 1 debe ir a B1. Asigna los auriculares a A1. Selecciona Potato y pulsa **Conectar**. | **Voicemeeter Out B1** |
| Sin Voicemeeter | Instala [VB-CABLE](https://vb-audio.com/Cable/) por separado si hace falta. Elige Audio Windows, el micrófono físico, los auriculares y **CABLE Input** como salida de emisión. | **CABLE Output** |

Cierra las llamadas y detén las emisiones. Deja la salida desactivada y pulsa **Probar micrófono**. Espera a que termine la prueba antes de activar la salida. Guarda silencio durante dos segundos y habla durante cuatro. Según los niveles, elige **Micro izquierdo** o **Micro derecho** y pulsa **Aplicar ruta**. Durante una prueba privada pulsa **Activar B1** o **Emitir**. En **Estudio de voz**, prueba **Radio**. Pulsa **Natural** para recuperar tu voz.

Si ambos canales llevan la misma señal de micrófono, elige el canal izquierdo. Si hay una advertencia de polaridad opuesta, usa un solo canal. Vuelve a comprobarlo tras cambiar el micrófono. **Comprobar B1** también muestra el nivel de entrada de Windows.

**Parar sonidos** detiene los clips. El micrófono puede seguir abierto. Para tener privacidad, silencia el micrófono físico o la salida principal B1 de Potato. Si grabas el audio del escritorio, la grabación puede incluir las escuchas privadas.

## Teclado en Relay 0.11.0

Pulsa **Ctrl+K**, escribe unas letras y pulsa **↓**. Con **Inicio** y **Fin** llegas al primer y al último pad. **RePág** y **AvPág** cambian de página. Si empiezas en el botón de auriculares, mantienes la escucha privada. Si el botón queda totalmente fuera de la vista, la primera pulsación de **Intro** o **Espacio** vuelve a mostrarlo en silencio.

Si la ventana es baja, desplázate hasta **Guardar** al final del editor. Abre el **Estudio de voz** con **…** junto al nombre del panel. Si falla el guardado, se conserva la última versión guardada de las escenas, las listas de audio y los ajustes de voz.

Si la biblioteca está bloqueada, espera un momento y vuelve a guardar. Si falla el guardado de una pronunciación, se conservan ambos campos mientras el panel siga abierto. Si no se puede dejar de supervisar una carpeta, seguirá bajo supervisión aunque guardes otro cambio.

## Accesos en el móvil

Después de vincular el móvil, toca **Accesos**, elige hasta seis sonidos y pulsa **Listo**. Puedes elegirlos con la salida desactivada. No sonarán mientras los eliges. Usa el lápiz para cambiar un sonido o pulsa **Todos** para volver a la biblioteca. Al desconectar o recargar se borra la selección.

## Relay 0.9.9

En el **Laboratorio de voz**, elige una grabación y cambia el tono. La primera comparación usa el efecto en vivo. La pista procesada incluye el rack activado para las otras voces. Para guardar un clip sin el rack, activa **Tono detallado** y vuelve a procesar la grabación.

## Controlar una lista desde el móvil

Inicia la lista en el PC. El móvil muestra la pista actual y la siguiente. **Saltar** avanza a la siguiente pista. **Finalizar** reproduce el cierre o termina la lista si no hay cierre. **Parar lista** detiene solo esa lista. **Solo auriculares** indica reproducción local. Para enviar el sonido a B1, comprueba que aparezca **B1 activo**.

## Relay 0.9.8

Abre **Probar señal → Respuesta de pads**. Verás cuánto tarda Relay desde la orden en el PC hasta el primer bloque procesado. Tras 20 inicios directos aparece p95, calculado con hasta 100 inicios. Usa **Reiniciar tiempos de pads** para comparar. Se excluyen la escucha previa, la red, el dispositivo y el chat. Si cambias un pad mientras se carga, vuelve a pulsarlo para oír la nueva versión.

## Relay 0.9.7

Si hay errores, abre **Revisar importación**. Comprueba la carpeta bajo el nombre del archivo. La flecha circular reintenta una fila y la lupa permite elegir otro archivo. **Reintentar todo** procesa solo los elementos pendientes. Los sonidos ya importados se conservan.

## Relay 0.9.6

Arrastra archivos WAV, AIFF, MP3, FLAC, Ogg Vorbis u Opus al panel. Estos formatos y la escucha previa en Opus funcionan sin FFmpeg. Para vídeo, FFmpeg sigue siendo útil. Si un MP3 antiguo empieza tarde, vuelve a importar el original y compara ambos sonidos con auriculares. Los sonidos guardados se conservan.

## Relay 0.9.5

Antes de iniciar la instalación, puedes cerrar la ventana con **Cancelar** o **Esc**. Antes de cambiar el formato de la biblioteca, Relay guarda una copia de la base de datos en `Backups`. Haz una copia aparte del audio.

## Relay 0.9.4 · Recuperar la voz

**Voz silenciada** indica que Relay retiene tu voz. Los sonidos pueden seguir oyéndose. Espera un momento. Si la voz no vuelve, pulsa **Reintentar voz** en el estudio de voz o selecciona de nuevo la voz en el teléfono. Elige **Clean** solo si quieres transmitir tu voz natural.

## Relay 0.9.3 · Prueba de audio

Después de conectar el audio, abre **F1 → Prueba de audio**. Sal de las llamadas, deja la salida desactivada y baja el volumen de los auriculares. **Probar auriculares** reproduce tres pulsos suaves solo en el retorno, de izquierda a derecha pasando por el centro. Potato aún puede enviar tu micro sin efectos a B1.

Elige **Probar micrófono**. Guarda silencio dos segundos y habla durante cuatro. Si reconoces el canal, pulsa **Usar micro izquierdo** o **Usar micro derecho**. La salida sigue desactivada. Repite la prueba si cambias de dispositivo o el resultado es dudoso. Relay no guarda tu voz durante la prueba.

## Relay 0.9.2 · Mis timbres

1. Deja la salida desactivada. Abre **Estudio de voz → Mis timbres**. Arriba verás el perfil activo de **Mi timbre**. Si quieres conservar un perfil sin guardar, pulsa **Guardar una copia**, escribe un nombre y elige **Guardar**.
2. Elige **Entrenar mi timbre**. Prepara dos grabaciones distintas de la misma frase, de 3 a 120 segundos cada una. Usa tu propia voz y una referencia que tengas permiso para usar. Pulsa **Entrenar localmente**. Si ya tienes un archivo `.rvcprofile`, elige **Importar perfil**. Ambas opciones sustituyen el perfil activo. Guarda una copia del resultado.
3. Conecta los auriculares como monitor. Selecciona un timbre guardado y pulsa **Escuchar**. Busca por nombre o `#ID` un pad de voz de entre 0,4 y 60 segundos. Selecciónalo y pulsa **Escuchar**. Usa **Parar escucha** para detener la reproducción. El perfil activo se mantiene.
4. **Activar** elige el perfil de **Mi timbre** y deja la salida desactivada. Si ya estás en directo, **Usar en directo** pide confirmación antes de cambiar la voz que oyen los demás. Comprueba la voz tras el cambio. **Exportar** guarda la copia seleccionada en un archivo. **Quitar** elimina solo la copia guardada tras pedir confirmación.

[Guía ilustrada en inglés](Handbook.md#my-timbres)

## Control desde el móvil

Esta función está desactivada al iniciar Relay. Usa solo una red privada de confianza. El móvil por wifi y el PC por wifi o Ethernet deben compartir la misma subred IPv4. Las pruebas se hicieron con una simulación. Aún no se ha verificado el funcionamiento en dispositivos físicos Android o iOS.

1. Deja la salida desactivada. En el PC, abre **Preferencias → Control remoto → Vincular un móvil** o pulsa el icono del teléfono en la parte superior. Elige la dirección del PC en esa red y pulsa **Iniciar vinculación**. Relay usa HTTPS en el puerto TCP local **47633** durante la sesión. El cortafuegos queda intacto. No expongas el puerto a Internet.
2. Escanea el código QR de tu PC o escribe la dirección HTTPS en el navegador del móvil. Relay crea un certificado TLS autofirmado para cada sesión. Abre los detalles del certificado en el navegador y compara **los 64 caracteres de la huella SHA-256** con las dos líneas del PC. **Si no puedes comprobarlos, si el navegador bloquea la conexión o si algún carácter difiere, pulsa Cancelar vinculación.** No instales certificados raíz ni desactives las protecciones.
3. Si todo coincide, pulsa **Mostrar código** en el PC. Introduce los ocho dígitos en el móvil y pulsa **Conectar**. Tras dos minutos o cinco intentos fallidos tendrás que iniciar otra vinculación. Mantén el código fuera de las emisiones y las pantallas compartidas.
4. Desde el móvil puedes leer los nombres de los pads y buscarlos. Con la salida activa puedes reproducir sonidos y cambiar de voz si has confirmado el canal del micrófono. En el modo «Solo pads» se bloquea el selector de voz. **Detener** para los sonidos. **Silenciar** silencia la salida de Relay. Solo el PC puede activar la salida o quitar el silencio.

La sesión admite un móvil. Para terminarla, pulsa **Revocar acceso** en el PC. Cerrar el panel mantiene la conexión. El acceso termina tras dos minutos sin contacto, al cabo de ocho horas como máximo o al cerrar Relay.

Para el navegador del PC, Stream Deck o Android por USB, usa por separado **Control remoto → Este PC y USB → Iniciar puente**. El puente local usa el puerto **47632** y su propio token de sesión. **Detener puente** deja abierta la conexión wifi. [Vinculación ilustrada](Handbook.md#phone-remote) · [Guía USB en inglés](Remote.md)

## Recuperar la sesión tras un cierre inesperado

**Silencia primero el micrófono en el propio dispositivo.** Sal de las llamadas y detén las emisiones. Si también falla el motor de audio o se reinicia Potato, la señal original del micrófono puede volver a B1.

Si en Potato tenías activado el envío a B1, el modo de solo pads o la opción **Aplicación en silencio**, el motor de Relay mantiene B1 en silencio mientras siga funcionando y reciba audio válido de Potato.

1. Vuelve a abrir la misma copia de Relay. Elige **Ajustes de audio → Recuperar en silencio**. Si falla, comprueba el micrófono original del canal 1, la asignación a B1 y los auriculares de A1. Mantén silenciado el micrófono físico y vuelve a intentarlo.
2. Si prefieres cerrar la conexión, elige **Ajustes de audio → Desconectar** y confirma. Puedes hacerlo aunque falle la comprobación de la ruta. El micrófono original podría oírse de inmediato.
3. Tras la recuperación, comprueba que siga activa la opción **Aplicación en silencio**. Al quitar el silencio, la voz puede volver a B1. Comprueba el canal en privado. Pulsa **Activar B1** por separado para volver a usar los pads y los efectos en directo.

Si el envío a B1 estaba desactivado y la aplicación no estaba silenciada, Relay se desconecta. En **Audio Windows**, Relay cierra los flujos de audio. Revisa los dispositivos y pulsa **Conectar**. [Guía completa en inglés](Handbook.md#recover-after-a-desktop-crash)

## Relay 0.9.0 · Guardar los últimos segundos de una aplicación

1. Conecta Relay a **Audio Windows** o a **Voicemeeter Potato**. Puedes dejar el envío desactivado. Elige **Captura → Micro → Repetición instantánea → No**.
2. Abre **Repetición de app → Elegir aplicación…**. Comprueba el nombre y el identificador del proceso (PID). La captura incluye los procesos secundarios, así que en un navegador puede abarcar varias pestañas.
3. Elige **5 s**, **15 s** o **30 s** y pulsa **Iniciar repetición de app**. Relay conserva los últimos segundos en memoria. Si cierras el panel, la grabación continúa.
4. Pulsa el icono rojo de grabación o haz clic derecho en el icono de Relay del área de notificación. **Parar y revisar** abre la toma. Pulsa **Guardar selección** para crear un pad. **Parar y borrar** descarta la toma.

Durante la **Repetición de app**, el atajo **Guardar audio reciente** detiene la grabación y abre la toma para revisarla. Con la repetición del micrófono, el atajo respeta la opción **Revisar antes de guardar**.

Para una grabación puntual, elige **Aplicación → Grabar aplicación**. Al volver a abrir Relay, la repetición sigue desactivada.

## Relay 0.8.9 · Compartir solo los fragmentos elegidos

1. Elige **Exportar paquete…** en el menú del tablero o de un pad. Para compartir varios pads, selecciónalos con Ctrl+clic y elige **Editar lote → Exportar paquete…**.
2. **Compartir copia** viene activado por defecto. El paquete incluye cada fragmento editado una sola vez, sin transcripciones, etiquetas ni acciones vinculadas. Los pads se llaman `Sound 001`, `Sound 002`, etc. Activa **Mantener nombres** si quieres conservar los nombres originales.
3. Escucha cada fragmento con el icono de auriculares y pulsa **Guardar copia…**.

**Paquete editable** incluye las grabaciones completas, incluso las partes descartadas, además de los nombres originales, las transcripciones y las etiquetas. Los paquetes de la versión 0.8.8 también contienen las grabaciones completas.

Con cortes muy precisos, la versión 0.8.8 podía guardar en el WAV un recorte anterior o la grabación entera. La 0.8.9 respeta los límites actuales y rechaza los fragmentos vacíos. Antes de compartir archivos WAV antiguos, vuelve a exportarlos y escúchalos.

## Relay 0.8.8 · Usar los pads con el micrófono silenciado en Potato

1. **Escuchar en privado.** En Potato, silencia solo el canal 1 del micrófono. Mantén su asignación a B1 y deja activas las salidas principales A1 y B1. Cuando Relay muestre **Canal de micro silenciado**, pulsa el icono de auriculares de un pad. El sonido se escucha por A1 sin enviarse a B1.
2. **Permitir el envío a B1.** La primera vez, pulsa **Solo escucha** para abrir **Ajustes de audio**. En **Voicemeeter Potato**, marca **Pads con el canal 1 silenciado** y confirma. Este permiso por sí solo no envía audio.
3. **Enviar sonidos.** En la ventana principal, pulsa **Activar pads**. Cuando aparezca **B1 · Solo pads**, pulsa el pad que quieras enviar. Los sonidos anteriores no se reanudan. Los cambios de voz y las escenas quedan desactivados.
4. **Volver al micrófono.** Pulsa **Desactivar pads** y espera a que aparezca **Aplicación en silencio**. Cuando quieras volver a hablar, reactiva el canal 1 en Potato y pulsa **Activar** en Relay. Tu voz natural ya puede oírse en B1. Para usar los pads y los efectos de voz, vuelve a pulsar **Activar B1**.

Relay detecta los cambios en la siguiente comprobación. Si se interrumpe la conexión de audio, tu micrófono podría volver a oírse en B1. Para hablar en privado, silencia el micrófono en el propio dispositivo. Al silenciar la salida principal B1 de Potato también silencias los pads.

## Detener sonidos y silenciar el micrófono

Activa los atajos globales en el panel de atajos. **Ctrl+Mayús+F10** detiene los sonidos y mantiene la voz elegida. **Ctrl+Mayús+F11** silencia la salida. Espera la confirmación antes de volver a pulsar. Los pads siguen desactivados al reactivar el micrófono. Estos dos atajos globales de teclado funcionan aunque el editor esté ocupado.

Un sonido nuevo ya no reutiliza el número de un pad eliminado. Tras actualizar, revisa los sonidos que faltan en las escenas y los botones externos, sobre todo los de Stream Deck.

## Atajos y soluciones

- Usa **Ctrl+K** para buscar y las flechas para seleccionar un pad. **Espacio** permite escucharlo en privado. **Intro** lo dispara si la salida está activa.
- **F2** abre el editor. **Ctrl+M** alterna la vista compacta.
- Si oyes tu voz dos veces, desactiva **Oírme** o la monitorización directa de la interfaz. El error `0x8889000A` puede indicar que otra aplicación usa los auriculares en modo exclusivo.
- Antes de actualizar, cierra Relay desde el área de notificación y guarda una copia de la biblioteca. La desinstalación desde Windows conserva los datos personales.


## Relay 0.3

Usa **F1 → Buscar en el manual** sin conexión. **Ctrl+J** abre la reproducción actual. En el menú del pad, [Clip Studio](ClipStudio.md) crea una copia editada. Compara dos cadenas en el [rack vocal](Rack.md). Asigna los botones 4 y 5 del ratón en los atajos. Windows reserva F12. Tras actualizar, puedes usar **Ctrl+Mayús+F9** para recuperar la voz natural.

## Relay 0.2

**Comprobar B1** muestra sesiones activas sin emitir un tono. En **Biblioteca** puedes guardar búsquedas, vigilar carpetas locales y crear una copia privada en ZIP. **Laboratorio de voz** permite comparar una grabación antes de emitirla.

**Referencia de voz** mide el nivel del micrófono durante diez segundos. Guarda la referencia para ajustar los pads a tu voz. Haz la prueba en privado.

## Relay 0.4

Abre **Diagnóstico de audio** para comprobar los niveles y los tiempos de procesamiento. Mantén el envío desactivado durante la prueba. En el menú del sonido, elige **Separación de pistas** para aislar la percusión sin descargar modelos. En el estudio de voz, **Prueba de escucha** permite comparar grabaciones a ciegas.

## Relay 0.5

Abre **Probar mezcla** en los ajustes de audio. **Mezcla de Relay** graba la voz y los sonidos antes del control de salida. Con Potato, **Recepción B1** comprueba la señal que recibe Windows. Sal de las llamadas antes de la prueba. Desactiva el envío antes de escuchar. No se añade un sonido a la biblioteca.

## Relay 0.6

Selecciona varios sonidos y abre **Editar lote → Igualar niveles**. Desactiva la salida y pulsa **Analizar sonidos**. Compara A y B con auriculares. Desmarca los cambios que quieras omitir antes de pulsar **Aplicar ganancias**. Ctrl+Z deshace todos los ajustes del lote.

## Voz, grabación y copia de seguridad

- Sal de las llamadas, conecta los auriculares, selecciona el canal del micrófono y deja la salida desactivada. En **Estudio de voz → Probar mi voz**, pulsa **Grabar 3 segundos**. Escucha la misma frase con distintas voces. Al cerrar el panel se descarta la toma. Potato puede seguir enviando el micrófono original a B1.
- En **Captura → Micro** o **Captura → Aplicación**, activa **Revisar antes de guardar**. Ajusta el inicio y el final y pulsa **Guardar selección**.
- Si faltan sonidos, abre **Biblioteca → Recuperar audio**. Elige una copia de seguridad o un paquete. Relay solo copia los archivos que faltan y coinciden exactamente. Conserva tus ajustes actuales.

## Anuncios en una escena

Inicia un bucle con **Reproducir**. Elige **Transición**, el mismo sonido, 50 % y 350 ms. En **Reproducir → Usar plantilla de voz**, rellena los campos y pulsa **Escuchar**. **Añadir frase** guarda también el sonido con el texto completo. Guarda la escena por separado. Una segunda transición al 100 % recupera el volumen original.

## Cambiar de voz y preparar sonidos

- En **Estudio de voz**, activa **Mantener para hablar**. Mantén pulsada una voz con el ratón, Espacio o Intro. Suelta para volver a la voz anterior.
- Si el chat corta el inicio, abre **Preferencias → Pulsar para hablar**. Prueba un retardo de 150 ms. Practica con Espacio y la salida desactivada. En el juego usa tu propia tecla de voz.
- En una escena o lista guardada elige **Revisar sonidos** y después **Mantener listo** para incluir todas las tomas alternativas y los sonidos finales.

## Mantener un sonido listo

En el menú **…** del sonido, elige **Mantener listo**. Abre **Biblioteca → Sonidos listos** para comprobar la lista. Un punto sólido indica que el comienzo está en memoria. Si el sonido es largo, Relay lee el resto del disco. La × lo quita de esta lista y lo conserva en la biblioteca.

## Novedades de Relay 0.8

- Guarda una escena y graba una frase en **Probar mi voz** con la salida desactivada. Abre **Mezcla de escena** y pulsa **Escuchar escena**. Si la escena se mantiene pulsada, ajusta **Soltar en** para probar el sonido final.
- **Elegir al azar** selecciona un sonido entre dos y doce. **Mostrar aviso** presenta un recordatorio dentro de Relay en el momento elegido.
- En **Diagnóstico de audio**, activa **Retener picos 1 s** para detectar sonidos muy breves.

## Novedades de Relay 0.7

- Pulsa F2 sobre un sonido. Compara el original con **B · Editado** al mismo volumen en los auriculares.
- En **Diagnóstico de audio → Niveles del mezclador** puedes ver por separado el micrófono, los sonidos, la mezcla y los auriculares.
- Activa **Mantener** en una escena y elige **Sonido al soltar**. Detener o silenciar cancela el sonido final.
- En **Atajos**, asigna un tablero al juego. **Pausar con perfiles de aplicación** suspende las tareas en segundo plano mientras el juego está en primer plano.
