# Notas de la 0.14.20

Texto de Lore para la 0.14.20. Lo pidió Producto el 29/11 (`lore/MENSAJE-DE-PRODUCTO-0.14.20.md`). Corto. Sin commit.

**Qué lleva:**
- el mapa de expedición nuevo del PDF del 29/11 (cuadros 208, 211 y 213);
- lo equipado en fichas (cuadro 210);
- tres arreglos: fuera el cartel central «OCULTACIÓN ROTA» (cuadro 212), el trueque del superviviente paga lo que anuncia, y «Nueva partida» tras «PARTIDA PERDIDA».

Solo Mac.

**Fuentes:**
- `producto/notas-2026-11-29-a/PLAN.md`;
- `producto/ENTREGA-0.14.20-ui.md`, `-arte.md`, `-gameplay.md` y `-red.md`;
- `producto/RUNS.md` (cuadros 208 a 213);
- las notas de la 0.14.19.

**Lo de Lore:** revisados los nombres de los huecos de las fichas. «ARMA SECUNDARIA» sale también en el Almacén, en lugar de «PISTOLA», a petición mía.

**Sin probar, para Producto:**
- **Nada se ha visto en la app.** El mapa nuevo, en el editor: una expedición recién empezada y un Trueque abierto.
- **UI no ha visto:**
  - desplazar el mapa con la rueda;
  - la tarjeta bajo el puntero y el voto a dos en ella;
  - un Refugio sobre el mapa nuevo;
  - el panel con un baúl de cuatro filas a 1280 × 800, que no cabe;
  - las fichas con un arma larga o una pistola puestas, y arrastrar a una ficha;
  - la animación del mapa al empezar.
- **El coste del fondo en movimiento** está sin medir en el Mac.
- **«Nueva partida» tras perder** solo está compilada y probada en la sala.

Es para Arturo y Ana: cuenta qué cambia al jugar. Va para Mac; lo del iPhone y el iPad, para la app que Arturo instala desde Xcode. Producto completa al publicar lo que va entre [corchetes]: el commit. Desde «Título» hasta el final es el texto de la release, con el formato de [NOTAS-UNITY.md](NOTAS-UNITY.md).

---

**Título:** Bastion 0.14.20: el mapa de expedición nuevo

Versión 0.14.20 (commit [commit]). El mapa de la expedición, como vuestra maqueta: curvas de nivel que se mueven despacio, caminos grises, iconos sin nombre y el panel de la escuadra a la derecha. Lo equipado, en seis fichas. Y tres arreglos de la 0.14.19. Solo para Mac.

## Partidas guardadas

- **La partida de la 0.14.19 sigue en la 0.14.20.** Una expedición a medias se dibuja con el mapa nuevo.

## Novedades de la 0.14.20

### El mapa de expedición

- **El fondo:** curvas de nivel finas sobre negro, de un terreno de verdad, que se mueven despacio.
  - Son de la meseta de Ozark, en Arkansas, del USGS 3DEP, que es de dominio público.
  - Es un solo fondo para todos los mapas.
- **Los caminos,** grises, con rectas, curvas y giros, y el borde un poco gastado. La misma expedición se dibuja siempre igual, y nunca se cruzan dos caminos: comprobado en 1.200 mapas.
- **Las paradas,** con su icono relleno, sin aro ni nombre:
  - **iconos de vuestra maqueta:** Saqueo, botiquín (Rescate, Mordido y El herido), Trueque y Refugio;
  - **iconos nuevos de Arte:** Limpieza (dos machetes cruzados), Sigilo (un ojo tachado), Asedio (un escudo con galones) y Guarida (la boca de una cueva);
  - **el jefe,** una calavera con cuernos, en rojo;
  - **las que aún no se ven,** un círculo gris.
- **A medias:**
  - La Lata va junto a la parada de la escuadra;
  - el camino andado se ve más claro;
  - las paradas a las que no se puede ir ahora, apagadas;
  - la elegida, con un aro blanco.
- **La tarjeta,** junto a la parada bajo el puntero o elegida: nombre, peligro, avisos, qué hay que hacer y, en la elegida, «Ir a esta parada». A dos, el voto va ahí.
- **Fuera:** la leyenda, las etiquetas, «AQUÍ», «ELIGE UNA PARADA» y el rojo de los caminos.
- **El panel, fijo abajo a la derecha** mientras el mapa se desplaza:
  - la escuadra, con nombre y salud;
  - el tablero;
  - lo equipado, en las seis fichas;
  - la mochila y, debajo, el baúl de La Lata.
- **«Volver a la base»,** abajo a la izquierda.
- **El mapa abre abajo,** con la base a la vista. A medias, con la parada de la escuadra en la parte baja de la ventana. Si no cabe, se desplaza.

### Lo equipado, en fichas

- **Seis fichas iguales en tres filas de dos:**
  - arma principal y secundaria (la pistola);
  - chaleco y cuerpo a cuerpo;
  - cinturón y cinturón.
- **Cada ficha** lleva el nombre de lo que tiene. Vacía, el de su hueco en gris y, en el combate, la silueta de lo que admite.
- **Debajo, la mochila.** Fuera el rótulo «EQUIPO».
- **El hueco de la pistola** se llama «ARMA SECUNDARIA», también en el Almacén.
- **Los retratos** se encogen para caber sobre el panel. Con ocho, van en dos columnas.

### Arreglos

- **Fuera el cartel central «OCULTACIÓN ROTA».** Quedan el sonido y la línea del registro.
- **El superviviente sin plaza paga lo que anuncia:** si dice 15 §, da 15. Antes, más adelante en la expedición, daba más de lo que decía.
- **Tras «PARTIDA PERDIDA», «Nueva partida»** entra directa en la primera parada, como desde el menú.

## Pendiente

- **Sin ver aún en la app:** todo lo de arriba, también a dos.
- **Con el dedo (iPhone, iPad),** nada de esto está visto.

## Lo que sigue sin arreglar

- **Entre vuestros dos Mac solo se entra en un sentido:** cuando aloja Arturo, a Ana le sale la partida, pero no entra.
  - La sala dice si el cortafuegos del Mac la cierra.
  - Cada intento queda escrito en `red.log`. Si os pasa, mandad el `red.log` de los dos (en el Mac, `~/Library/Application Support/Bastion-Unity/Bastion/`).
- **Lo que más sospechamos:** desde la 0.14.8 cada versión se queda en Aplicaciones junto a las anteriores, y con varias copias el Mac puede dejar a la nueva sin «Red local». Antes de probar, en los dos Mac: borrad todos los Bastion menos el 0.14.20, mirad que esté activado en Ajustes del Sistema › Privacidad y seguridad › Red local, y probad los dos por wifi.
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
| `Bastion-0.14.20-mac.zip` | Mac con Apple Silicon o con Intel: es la misma app para los dos |

## Avisos

- **Solo para Mac:** mientras juguéis en dos Mac, no sale versión para Windows.
- **Los dos jugadores, con la 0.14.20:** con la 0.14.19 no se puede jugar juntos.
- **En el Mac,** la app se llama «Bastion 0.14.20» y no sustituye a la 0.14.19. Borrad las versiones viejas, como «Bastion 0.14.19»: con varias, el Mac puede dejar a la nueva sin red local. Las partidas y los ajustes son los mismos. Si teníais la vieja en el Dock, poned la nueva.
- **En el iPhone y el iPad,** la app se instala desde Xcode. No hay versión para Linux ni para el navegador.
- **Firma:** *ad hoc*. La primera vez que se abre cada versión, Ajustes del Sistema → Privacidad y seguridad → «Abrir igualmente».
- **En el Mac, para jugar a dos:** en Ajustes del Sistema → Privacidad y seguridad → Red local, activad «Bastion 0.14.20». Si salen otras, borradlas.
- **Cortafuegos del Mac:** con cada versión, el Mac vuelve a preguntar si la app puede aceptar conexiones entrantes y si puede buscar en la red local: «Permitir» en los dos.
- **Para jugar,** mejor enchufado y sin modo de bajo consumo.
