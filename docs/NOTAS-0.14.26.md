# Notas de la 0.14.26

Texto de Lore para la 0.14.26 (5/12). Sin commit.

**Qué lleva:**
- las notas de Arturo del 5/12: el informe (I01–I11) y las notas N1–N19, menos N11, N12 y N18;
- el segundo informe (J01–J08);
- lo elegido en los cuadros 230 a 236.

**Fuentes:**
- `producto/notas-2026-12-05/PLAN.md` y la sección «NOTAS DEL 5/12» de `producto/TABLERO.md`;
- los partes `producto/ENTREGA-0.14.26-*.md` de UI, Red, Gameplay, Arte y Lore;
- `gameplay/MENSAJE-DE-PRODUCTO-0.14.26-cuadro-236.md` y los retoques de `lore/MENSAJE-DE-PRODUCTO-0.14.26-notas2.md`.

**Para Producto, antes de publicar:**
- **La dificultad (cuadro 238):** se queda, también el Asedio, y va escrita con lo que midió Bots. Saqueadores sale más difícil también con el Motor silencioso (48 → 34 victorias), así que lo digo aparte de los otros tres.
- **«Pendiente» lo cambió Producto tras la pasada de Pruebas** (5/12, 21:40; `producto/PASADA-0.14.26-pruebas.md`).
- **En «Lo que sigue sin arreglar»** dejo «la tarjeta tapa la parada de al lado» y «el mapa del Duo acaba en recto». Nadie dice si el mapa nuevo los arregla. Quito «Partidas guardadas tapa la portada», porque el menú nuevo ya no tiene ese panel.
- **Los bots:** las pruebas de los bots que fallan por el ruido de La Lata (2, según Gameplay) no salen en las notas. No las ve el jugador.

---

**Título:** Bastion 0.14.26: La Lata llega con la escuadra, un menú nuevo y el trueque en fichas

Versión 0.14.26 (commit [commit]). Son las notas y los dos informes de Arturo del 5/12. La Lata empieza en la entrada, junto a la escuadra, y hace ruido al llegar. «Jugar» separa Un jugador y Multijugador, cada uno con sus partidas. El mapa de la expedición, las características y el Trueque cambian de aspecto. A dos, volver a la base es una propuesta y una respuesta, y quien está en el menú puede recibir «Pedir que siga».

## Partidas guardadas

- **La partida de la 0.14.25 sigue en la 0.14.26.**
- **Los puntos de característica que pusisteis en Salud o en Movimiento vuelven como puntos por gastar,** y lo que subían se quita. Un soldado entero sigue entero (7 de 7 pasa a 5 de 5); un herido conserva su salud si cabe (3 de 7 pasa a 3 de 5).
- **Una partida guardada a mitad de parada** sigue con La Lata donde estaba y sin su ruido. La siguiente parada ya sale con La Lata en la entrada.

## Novedades de la 0.14.26

### La Lata llega con la escuadra

- **La Lata empieza en la entrada, junto a la escuadra,** a unas 4 casillas. Antes estaba a 32–48 casillas. Se va al objetivo y se vuelve a la entrada.
- **Al llegar hace ruido:** lo oyen los muertos a 26 casillas o menos, como una granada. Con aguacero llega a 21 casillas, y con tormenta, a 16. Suelen oírlo de 7 a 9 muertos, y cada uno trae a su grupo hacia La Lata en el turno de los muertos. Al empezar la parada se avisa: «La Lata ha hecho ruido al llegar. Los muertos que lo han oído vienen hacia ella.».
  - No rompe la ocultación, y los vivos (los Cuervos) no vienen a mirar.
  - No adelanta la horda de fuera.
- **La Lata no sale hasta el turno 3,** lo que se tardaba en llegar a ella. Encima de «Evacuar» lo pone: «Sale en el turno 3». Se puede subir antes: si estáis todos dentro, La Lata espera, el turno pasa solo y sale al empezar el turno 3. Nadie cae y no se pierde la parada.
- **Con el Motor silencioso,** La Lata llega sin hacer ruido, en los dos niveles. La horda sigue tardando como antes: no llegan zombis en los 2 primeros turnos, ni en los 4 primeros con el segundo nivel.
- **Donde no cambia:**
  - en la Travesía, La Lata espera en el otro extremo y no hace ruido;
  - en Separados, sigue entre los dos grupos, y tampoco sale antes del turno 3;
  - en el Asedio, llega en su turno de siempre, y hace el ruido entonces;
  - en las carreteras largas de la Evacuación, a veces se queda donde estaba, para que haya civiles que rescatar.
- **Cambia la dificultad.** Lo hemos medido con el bot, 50 combates por parada, no jugando:
  - más fáciles: el Asedio, porque La Lata llega junto a la escuadra, y la Guarida;
  - más difíciles sin el Motor silencioso: Rescate, Mordido y Separados; Saqueadores, también con él;
  - el Motor silencioso vale ahora mucho más.

  Se queda así y se ajusta cuando juguéis: decidnos lo que notéis.

### El menú

- **«Jugar»** lleva a Un jugador, a Multijugador o a Volver. Esc vuelve un paso.
- **Cada modo tiene sus partidas,** como ya pasaba por dentro desde la 0.14.18. En Un jugador salen bajo «Nueva partida», cada una con su nombre, su fecha, «Renombrar» y «Borrar».
- **En la sala,** quien aloja ve sus partidas de multijugador mientras espera al compañero.
- **Ya no hay panel en el centro,** así que en el móvil no tapa la portada.

### El mapa de la expedición

- **Entero y quieto,** con las proporciones del terreno, menos curvas de nivel (una de cada dos, discontinua) y los colores de la maqueta de Arturo.
- **El panel de la escuadra va a la izquierda,** y el mapa ocupa el resto: ninguna parada queda debajo del panel. La carta de una parada se abre hacia el centro del mapa.
- **La base lleva el símbolo de los Refugios,** sin cochecito. La parada donde estáis lleva solo el anillo.
- **Los puntos son opacos** y los caminos se cortan en el borde de cada icono.
- **Al pasar el cursor,** el icono pasa a blanco.
- **Fuera la línea de abajo** «Se vuelve a la base desde un Refugio o al superar el capítulo.». Lo sigue diciendo la tarjeta del Refugio.
- **A dos,** la parada que pincha cada uno sale en el mapa del otro, con su camino y en su color.
- **El botiquín se usa desde el mapa,** como las medicinas: «Curar a …» en el panel de la escuadra. Cura 8 de golpe y se gasta entero, aunque falte menos. En combate sigue igual: dos usos de 4.

### Características

- **La salud y el movimiento ya no se suben con puntos:** solo con habilidades. Las acciones, como antes, con el rango.
- **Cada característica es una fila** con su icono, su nombre, su cifra y «+». Fuera el «de 85».
- **Al pasar por el «+»,** la cifra sale en verde con lo que quedaría.
- **Si una subida pide varios puntos,** el número va en la esquina del «+», y el «+» los gasta de golpe. Sin puntos bastantes, sale apagado.
- **Las explicaciones de «con un punto no llega»** ya no salen. La ayuda dice qué hace la característica.

### Verde y rojo

- **Lo que da más sale en verde y lo que da menos, en rojo:** en las fichas de armas, objetos, mejoras y chalecos, en el tablero de habilidades y en las ayudas.
- **El color va por lo que te conviene:** el −50 de puntería que la Supresión le pone al enemigo sale en verde. El humo, que vale para los dos lados, va sin color.

### El Trueque

- **Dos inventarios de fichas, como en Baldur's Gate 3:** lo tuyo a la izquierda y lo del mercader a la derecha.
- **Cada ficha** lleva su dibujo, cuántas hay, «PUESTO» si lo lleva puesto y su precio. Lo que te pagan sale en verde, y lo que no puedes pagar, en rojo.
- **Al pasar el cursor,** la carta con el nombre, qué es y sus cifras, en verde o en rojo frente a lo que lleva el soldado en ese hueco.
- **Pulsar una ficha la compra o la vende al momento.** Lo que lleva puesto pregunta antes: «¿Cambiar el fusil de cerrojo que lleva puesto por 55 §?».

### Volver a la base a dos

- **Una propuesta y una respuesta.** Quien pulsa «Volver a la base» ve la ayuda (se acaba la expedición, todos se curan y las mochilas se guardan) y «Proponer volver».
- **Al otro le sale «Arturo propone volver»,** con «Volver a la base» y «Seguir la expedición». Si no contesta en 30 segundos, se sigue la expedición.
- **Si los dos lo piden a la vez,** se vuelve una sola vez. Antes, el segundo se rechazaba sin que se viera y la propuesta se aceptaba sola a los 30 segundos.
- **Mientras vuelve, «Volviendo a la base…».** Si falla, el motivo y «Reintentar».
- **Quien propone puede retirarlo** mientras espera.

### A dos, en combate

- **«Pedir que siga»:** si quien tiene el turno abre el menú, la partida se para, y el otro tiene «Pedir que siga» bajo «Partida en pausa». Al del menú le sale «Ana pide seguir.». Es solo una petición: la pausa la quita quien la puso. Se puede pedir otra vez a los 10 segundos.
- **Con el menú abierto en el turno del otro,** la partida no se para, como desde la 0.14.23, y ahora el menú lo dice: «Turno de Ana: la partida no se para.».
- **En el turno del otro se puede ordenar la mochila** de tus soldados. Lo demás (soltar, coger, dar, usar, equipar) sigue esperando a tu turno.
- **El primer turno se alterna entre paradas:** una parada empieza uno, la siguiente el otro.
- **La planta de la casa no cambia al pasar el ratón** por la casa donde actúa el compañero.

### En combate

- **Fuera el aviso «puedes planear los movimientos»** de encima de la barra y del cartel del turno del compañero.
- **Al empezar tu turno, la cámara va a tu soldado.** Ya lo hacía, y lo hemos vuelto a mirar. Si no os pasa, mirad que «Cámara al soldado» esté encendido en Ajustes. Si movéis la cámara justo antes, espera un segundo.
- **En el móvil, cualquier toque quita «TU TURNO»,** también en la barra y en los botones.
- **Los huecos de arma vacíos** enseñan la silueta del fusil, la pistola o el cuchillo en gris claro.
- **Algunas máquinas expendedoras se registran:** una de cada tres, en la calle y en la comisaría. Una máquina entera siempre tiene algo; las que no tienen nada, y las ya registradas, se ven vacías o reventadas. Dan suministros, como una caja: «Ana abre la máquina expendedora: monedas y latas de refresco (+12 §).».
- **Las celdas de la comisaría** se ven desde el pasillo, a través de las rejas, con los muertos encerrados dentro.

### Las figuras

- **El equipo se ve en el soldado:** el chaleco y el de placas, en el torso; lo del cinturón, en su sitio (granada, molotov, botes de humo, botiquín con cruz). Lo que se gasta desaparece.
- **Todos llevan mochila a la espalda.** En la moto, la del conductor no se ve si alguien va detrás, para que no la atraviese.
- **Los cinco trajes que traían chaleco de serie** llevan ahora otro torso, para que nadie parezca llevar chaleco sin llevarlo.
- **Las manos en el manillar de la moto** ya no se cruzan.
- **Al ponerse en vigilancia,** el soldado gira hacia el enemigo a la vista más cercano.

### Textos

- **«Un jugador»** en vez de «en solitario»: «Ya hay 5 partidas de un jugador guardadas.».
- **En el glosario, «Puntos de característica»** dice cuáles se suben: todas menos la salud, el movimiento, las acciones y el blindaje.

## Pendiente

- **Visto con la app, a uno y a dos:** volver a la base a dos (aceptar, rechazar, retirar, dejar pasar los 30 s y proponer los dos a la vez), la pausa con «Pedir que siga», la parada que pincha el otro, una partida de la 0.14.25 con un punto en Salud, el menú, el mapa, el Trueque y una parada entera con La Lata saliendo sola en el turno 3.
- **Sin ver aún en la app:** ordenar la mochila en el turno del otro, la planta de la casa con el compañero dentro, el botiquín desde el mapa, las máquinas expendedoras, el equipo sobre el soldado, «Evacuar» apagado con varios soldados y dos paradas seguidas para ver que el primer turno se alterna.
- **La dificultad con La Lata en la entrada** se ajusta con lo que notéis al jugar. Arriba, lo que midió el bot.

## Lo que sigue sin arreglar

- **Entre vuestros dos Mac solo se entra en un sentido:** cuando aloja Arturo, a Ana le sale la partida, pero no entra. El `red.log` que leímos era de otro Mac. Para saber la causa hacen falta los dos vuestros, el del Mac que aloja y el de Ana. Están en Finder › Ir › Ir a la carpeta… › `~/Library/Application Support/Bastion-Unity/Bastion/`. Mandadlos, con la hora del intento y si alguno iba por cable.
- **La tarjeta de una parada tapa la parada de al lado** mientras está abierta.
- **En el Duo, el dibujo del mapa acaba en recto** a un poco de los bordes.
- Lo demás pendiente sigue como en las notas de la 0.14.23.

## Descargas

| Archivo | Para |
|---|---|
| `Bastion-0.14.26-mac.zip` | Mac con Apple Silicon o con Intel: es la misma app para los dos |

## Avisos

- **Solo para Mac.**
- **Los dos jugadores, con la 0.14.26:** con la 0.14.25 no se puede jugar juntos.
- **En el Mac,** la app se llama «Bastion 0.14.26» y no sustituye a la 0.14.25. Borrad las versiones viejas: con varias, el Mac puede dejar a la nueva sin red local. En Ajustes del Sistema → Privacidad y seguridad → Red local, activad «Bastion 0.14.26».
