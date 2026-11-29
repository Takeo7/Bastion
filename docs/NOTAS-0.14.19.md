# Notas de la 0.14.19

Texto de Lore para la 0.14.19. Lo pidió Producto el 29/11 (`lore/MENSAJE-DE-PRODUCTO-0.14.19.md`, punto 12). Corto. Sin commit.

**Qué lleva:**
- las nueve notas de Arturo del 28/11 por la noche (cuadros 205 y 209);
- el cuarto PDF, la interfaz en partida (cuadro 207);
- los arreglos de antes: la moto a dos y el aviso del cortafuegos.

Solo Mac.

**Fuentes:**
- `producto/notas-2026-11-28-c/PLAN.md` y `notas-2026-11-28-d/PLAN.md`;
- `producto/ENTREGA-0.14.19-gameplay.md`, `-ui.md`, `-arte.md`, `-red.md` y `-lore.md`;
- `producto/RUNS.md` (cuadros 204 a 209);
- las notas de la 0.14.18.

**Lo de Lore, en el árbol y sin commit:**
- «Parada» en todos los textos;
- La Horda en tres líneas;
- la defensa, la esquiva y el blindaje;
- el Motor silencioso, «Mapa ampliado» y el superviviente sin plaza;
- la diana en el glosario, el objetivo del Saqueo y el aviso del que se queda sin soldados.

**Sin probar, para Producto:**
- **Nada se ha visto en la app** ni a dos; nada con el dedo.
- **UI no ha visto:**
  - el contador de FPS en su sitio nuevo y la ayuda del retrato con las cifras;
  - la tarjeta de la diana con el precio, ni comprar una casilla de 2 o de 3;
  - hablarle al superviviente sin plaza, «Despedir», que se vaya solo, ni su respuesta en el bocadillo, que es larga (hay una corta preparada);
  - «Registrar» con una sola opción, ni el registro desplegado;
  - más de 4 retratos;
  - la barra de tiempo, sin sala en el laboratorio.
- **Arte no ha visto:** la moto a dos en la app ni con dos apps; el giro con otras armas que el cuchillo.
- **Bots** aún no ha medido las barras a la mitad ni el modo único; solo la primera parada, con el bot de Gameplay.
- **El cortafuegos bloqueado** (`socketfilterfw`) no se ha visto: lo dirá el `red.log` de Arturo.

Es para Arturo y Ana: cuenta qué cambia al jugar. Va para Mac; lo del iPhone y el iPad, para la app que Arturo instala desde Xcode. Producto completa al publicar lo que va entre [corchetes]: el commit. Desde «Título» hasta el final es el texto de la release, con el formato de [NOTAS-UNITY.md](NOTAS-UNITY.md).

---

**Título:** Bastion 0.14.19: «Parada», la diana y el combate más limpio

Versión 0.14.19 (commit [commit]). Vuestras notas del 28/11 por la noche y el cuarto PDF:
- las etapas se llaman «paradas»;
- el tablero es una diana;
- las barras dan la mitad;
- un solo modo, sin niveles, con un soldado por jugador;
- el superviviente que no cabe os cambia cosas por suministros;
- en el combate, los retratos a la izquierda y el inventario siempre a la vista.

Solo para Mac.

## Partidas guardadas

- **La partida de la 0.14.18 sigue en la 0.14.19.**
- **Una expedición a medias conserva su mapa,** y puede tener aún algún suceso de los que se van.
- **Una partida empezada con nivel lo conserva,** aunque ya no se nombra, y también sus soldados: lo de empezar con uno es para las partidas nuevas.
- **Si ya teníais la Radio,** la seguís teniendo.

## Novedades de la 0.14.19

### «Parada»

- **«Etapa» pasa a «Parada»** en todo el juego: «Parada 3 de 7», «PARADA SUPERADA», «Siguiente parada».

### Un solo modo, con un soldado

- **No se elige nivel.** El modo único lleva los muertos y la horda de Fácil, y el botín de Difícil, que es menos que el de Fácil. «Nueva partida» empieza al pulsarla.
- **Cada jugador empieza con un soldado,** y no hay más en la base: los demás se consiguen rescatando.
  - **A uno,** si cae el único, la partida se pierde.
  - **A dos,** el que se queda sin soldados mira la expedición hasta que el otro rescate a alguien; entonces manda en la mitad. Un superviviente es de quien le habló, o del compañero si a ese no le cabe ninguno más.
- **Se queda duro, como pedisteis:** el bot, con un soldado, gana 26 de 40 primeras paradas; las otras 14 acaban la partida.

### El superviviente sin plaza

- **Con La Lata llena, el superviviente ya no se une ni se pierde fuera.** Os dice que no queda sitio y os da suministros por lo que le deis.
- **Quien le habló, a su lado,** le suelta cosas de su mochila en «DAR AQUÍ». Cada una se paga como en el Trueque, sin «Buen trato», y no gasta acciones. Un clic en una cosa dice cuánto da.
- **Se va al pulsar «Despedir»,** o solo al acabar vuestro turno. La parada cuenta igual.

### Las barras y el tablero

- **Cada barra da la mitad:** entre un 3 y un 5 %, y en Forma física, entre 2 y 3 de esquiva. Sigue dando un punto.
- **El tablero es una diana:**
  - las casillas de los dos anillos de dentro cuestan 1 punto, las de los tres siguientes 2 y las de los dos de fuera 3;
  - las zonas se ven por el tono, con una línea donde cambia el precio;
  - el rango sube con los puntos gastados.

### Explicado mejor

- **Defensa:** «le fallan más». Quien le ataca acierta tantos puntos menos.
- **Esquiva:** «no le fallan más», pero algunos aciertos solo le rozan y le hacen la mitad de daño.
- **Blindaje:** cada golpe que le llega le hace menos daño. Ahora tiene su ayuda en la hoja.
- **La Horda,** en la ayuda del medidor de ruido, en tres líneas:
  - son los muertos que llegan de fuera del mapa;
  - vuestro ruido llena el medidor;
  - a 90 dB llega una oleada.

### El combate

- **Fuera la barra de arriba** (BASTION, «CAPÍTULO 1», «Menú»): el menú, con Esc.
- **Los retratos van en columna a la izquierda,** solo con retrato y nombre. Fuera la ficha de abajo.
  - La salud, las acciones, el movimiento y el arma, en cifras, salen en la ayuda del retrato: «Salud 4/5», «Acciones 1/2», «Movimiento 5/8», «Arma: Cuchillo».
  - La hoja entera del soldado, con H o con un clic en el retrato ya elegido.
- **Sobre cada soldado,** dos líneas naranjas bajo la vida: sus acciones.
- **El inventario, siempre a la vista abajo a la izquierda:** Equipo, Mochila y «Dar a», sin botón «Mochila».
  - La mochila sigue de 4 × 3, que es lo que cabe en ella.
  - Las casillas van separadas, también en el Almacén.
  - Fuera «Cómo mover» y su ayuda.
- **La ranura del arma** dice «ARMA PRINCIPAL».
- **Bajo el nombre de la misión,** siempre la frase con el objetivo. La del Saqueo dice ahora «Registrad lo que podáis y salid en La Lata».
- **El registro va bajo el ruido y plegado:** «Registro (2)»; al pulsarlo, salen las líneas.
- **Fuera:**
  - el contador de pasos de la barra;
  - el cartel «… ha roto la ocultación».
- **«Registrar» con una sola opción posible** la hace con el mismo clic.
- **«Hacerse sitio» es un giro:** una vuelta con el arma y el daño a todos a la vez; los que mueren caen juntos.
- **La barra de tiempo** vuelve a estar entera en cuanto acabáis el turno. Si lo que queríais era que se rellene cada vez que os vuelve el mando, decídnoslo: es otra regla.
- **La moto ya no tapa la vista:** es cobertura baja, como un coche aparcado. Se ve y se dispara por encima.
- **El contador de FPS** va arriba a la izquierda en el combate, y arriba a la derecha en la base.

### El mapa y la base

- **Fuera los sucesos de elegir** del mapa de la expedición: en su lugar hay combates.
- **«Radio» es ahora el nivel 2 de «Mapa ampliado»** (160 §): otra parada más a la vista y los avisos de todas las del capítulo. Sola ya no se vende.
- **Motor silencioso:** «No llegan zombis durante los dos primeros turnos» (en el nivel 2, los cuatro primeros). Antes decía «La horda, desde el turno 3».
- **A dos, en la salida en moto** ya se ve a los dos sentados; antes iban un poco por detrás de la moto.

## Pendiente

- **Las barras a la mitad y el modo único,** sin medir aún con los bots en partidas enteras.
- **Sin ver aún en la app:** todo lo de arriba, también a dos.
- **Con el dedo (iPhone, iPad),** el combate se queda como estaba.

## Lo que sigue sin arreglar

- **Entre vuestros dos Mac, la conexión aún no llega:** cuando aloja Arturo, a Ana le sale la partida, pero no entra.
  - Esta versión mira mejor si el cortafuegos del Mac cierra la partida, y lo dice en la sala.
  - Cada intento queda escrito en `red.log`. Si os pasa, mandad el `red.log` de los dos (en el Mac, `~/Library/Application Support/Bastion-Unity/Bastion/`).
- **Lo que más sospechamos:** desde la 0.14.8 cada versión se queda en Aplicaciones junto a las anteriores, y con varias copias el Mac puede dejar a la nueva sin «Red local». Antes de probar, en los dos Mac: borrad todos los Bastion menos el 0.14.19, mirad que esté activado en Ajustes del Sistema › Privacidad y seguridad › Red local, y probad los dos por wifi.
- **Unirse no se ha probado entre dos ordenadores:** las pruebas se han hecho con las dos apps en el mismo ordenador.
- **El superviviente sin plaza, al irse,** desaparece sin andar.
- **Puede quedar alguna parada sin motivo al andar:** se ha quitado la del grupo que no se ve, pero no se han medido las de las puertas, el fuego, las caídas, los objetos y los supervivientes a mitad de una marcha. Si lo veis, apuntad dónde.
- **En el plano corto de un golpe junto a un muro de fuera,** la cámara puede salir un instante al otro lado. En la escalera ya no: ahí corta.
- **El icono de la esquiva** en la hoja (las flechas «»»») no se entiende sin su ayuda.
- **Algunas ayudas de la hoja** solo dicen el nombre (la salud, la voluntad, el daño…) y no qué es.
- **«Alojar» con una partida guardada** enseña la hoja «Empezando una partida nueva», aunque abre la guardada.
- **Un soldado o un cuerpo** puede quedar tapado por un edificio sin descubrir.
- **Los marcos de una casa sin descubrir** se ven claros, como si diera la luz de la calle.
- **Una farola** puede quedar en el bordillo, delante de las puertas de La Lata.
- **El aviso del compañero caído** («Pierre Lambert ha caído · Ver (F)») tapa «Turno enemigo».
- **Los guardias sentados de la hoguera,** con la cámara normal, parecen de pie.
- **Quedan saltos de animación:**
  - un soldado se levanta de golpe;
  - algunos muertos suben el brazo o bajan el cuerpo de golpe;
  - el malherido de la Camilla, si muere, se pone de pie de golpe antes de caer.

  Si veis alguno, apuntad dónde y cuándo.
- **La dificultad** se ajusta jugando: apuntad lo que notéis.
- **La sincronía vertical con la pantalla dormida,** o apagada al momento con una esquina activa, está sin probar.

## Descargas

| Archivo | Para |
|---|---|
| `Bastion-0.14.19-mac.zip` | Mac con Apple Silicon o con Intel: es la misma app para los dos |

## Avisos

- **Solo para Mac:** mientras juguéis en dos Mac, no sale versión para Windows.
- **Los dos jugadores, con la 0.14.19:** con la 0.14.18 no se puede jugar juntos.
- **En el Mac,** la app se llama «Bastion 0.14.19» y no sustituye a la 0.14.18. Borrad las versiones viejas, como «Bastion 0.14.18»: con varias, el Mac puede dejar a la nueva sin red local. Las partidas y los ajustes son los mismos. Si teníais la vieja en el Dock, poned la nueva.
- **En el iPhone y el iPad,** la app se instala desde Xcode. No hay versión para Linux ni para el navegador.
- **Firma:** *ad hoc*. La primera vez que se abre cada versión, Ajustes del Sistema → Privacidad y seguridad → «Abrir igualmente».
- **En el Mac, para jugar a dos:** en Ajustes del Sistema → Privacidad y seguridad → Red local, activad «Bastion 0.14.19». Si salen otras, borradlas.
- **Cortafuegos del Mac:** con cada versión, el Mac vuelve a preguntar si la app puede aceptar conexiones entrantes y si puede buscar en la red local: «Permitir» en los dos.
- **Para jugar,** mejor enchufado y sin modo de bajo consumo.
