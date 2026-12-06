# Notas de la 0.14.28

Texto de Lore para la 0.14.28 (6/12). Sin commit.

**Qué lleva:**
- las notas de Arturo del 6/12: cargar a alguien, «Aplicar» en las características, la escuadra delante de La Lata, el muerto que sale por la ventana y el golpe con el bate;
- la maqueta del mapa de expedición;
- el Almacén del Duo con tres filas;
- lo elegido en los cuadros 249 a 254.

**Fuentes:**
- los partes `producto/ENTREGA-0.14.28-*.md` de Gameplay, UI (también el de la maqueta del mapa) y Arte;
- los cuadros 249 a 254 en `producto/RUNS.md`;
- `lore/MENSAJE-DE-PRODUCTO-0.14.28-notas-version.md`.

**Para Producto, antes de publicar:**
- **El muerto más cercano al empezar:** Gameplay lo midió con el primer giro de La Lata (su punto 2), antes de los cuadros 253 y 254. Por eso va sin números: solo «más cerca en los mapas abiertos, más lejos en los interiores».
- **La bajada del bate** sigue tapada por la espalda y la mochila con la cámara del Tajo (parte de Arte, punto 4). No la pongo como arreglada ni como pendiente: decide tú si va.
- **«Lo que sigue sin arreglar»** es lo de la 0.14.27 con un cambio:
  - la tarjeta que tapa la parada de al lado queda solo para el Duo, porque en el Mac la ficha sale ahora en su columna, lejos de la parada (parte de la maqueta);
  - el borde recto del mapa del Duo lo dejo, porque ningún parte lo mira con el fondo nuevo.
- **«Pendiente» está vacío,** para que lo rellenes con lo no visto.

---

**Título:** Bastion 0.14.28: la escuadra delante de La Lata, «Aplicar» en las características y el mapa nuevo

Versión 0.14.28 (commit [commit]). Son las notas de Arturo del 6/12. La escuadra empieza delante de La Lata, cargando a alguien se anda 2 casillas menos que lo normal y las características se suben con «−», «+» y «Aplicar». El mapa de expedición queda como la maqueta de Arturo.

## Partidas guardadas

- **La partida de la 0.14.27 sigue en la 0.14.28.**
- **Una parada a medias** sigue como estaba: La Lata y la escuadra se quedan donde estaban. Lo nuevo sale desde la siguiente parada.

## Novedades de la 0.14.28

### Cargar a alguien

- **Quien carga anda 2 casillas menos que su movimiento.** Antes eran 6 como mucho, tuviera el movimiento que tuviera.
- **Cuenta todo su movimiento:** el del soldado, sus habilidades, su equipo y el extra de la escuadra oculta.
  - Un soldado de 8, con la escuadra a la vista: 6, como antes.
  - Uno de 10: 8.
  - Con la escuadra oculta: 9 en vez de 6.
- **Vale para los dos:** quien tiene la pierna rota y el malherido de la Camilla.
- **El área de andar y la hoja del soldado** ya lo cuentan: con la escuadra oculta, 9 de 11.

### Características con «Aplicar»

- **Cada característica lleva «−» y «+».** «+» pone una subida y «−» quita la última que has puesto.
- **Nada se gasta hasta «Aplicar».** Mientras, la cifra sale en verde, como quedaría, y arriba se ven los puntos que quedarían.
- **En la esquina de «+»** está lo que pide la siguiente subida. Si no llegan los puntos, se apaga.
- **Salir sin aplicar lo descarta,** sin preguntar: cambiar de pantalla, cerrar «Características» en el mapa o plegar la escuadra.
- **Cambiar de soldado no lo descarta:** lo puesto en cada uno se guarda hasta salir.
- **A dos,** lo puesto sin aplicar solo lo ve quien lo pone. Al compañero le llega lo aplicado.
- **Sin puntos,** «Aplicar» no sale.

### El mapa de expedición

- **Como la maqueta de Arturo:**
  - el título, arriba a la izquierda;
  - la escuadra, en una columna negra a la izquierda, con «Volver a la base» al pie;
  - el mapa, centrado;
  - la ficha de la parada, en una columna a la derecha.
- **La ficha** sale al elegir una parada o al pasar el puntero por ella. Sin ninguna, la columna queda vacía y el mapa no se mueve.
- **En el Duo,** la ficha sigue junto a su parada: con la columna, el mapa quedaría muy pequeño.
  - El título y «Volver a la base» siguen a la derecha de la escuadra.
- **El fondo** es el de curvas finas y juntas de la maqueta.
- **El camino ya recorrido** sigue más claro que los demás.

### La Lata y la escuadra al empezar

- **La Lata queda con el morro hacia dentro del mapa** y la escuadra empieza delante, nunca entre La Lata y el borde más cercano.
- **La escuadra empieza** fuera de los edificios y del camino por donde sale La Lata, y lejos de los muertos si hay sitio.
  - En los mapas abiertos empieza algo más cerca de los muertos que antes; en los interiores, más lejos.
- **Al irse, sale marcha atrás.** Donde solo hay hueco por delante, queda con el morro hacia ese hueco y sale de frente.
- **Donde no hay hueco, el mapa lo abre.** En algunos campings hay un claro nuevo en el bosque, y en la calle se quita lo que estorba, como una barricada.
- **Si ni así tiene por dónde,** cierra las puertas y se desvanece aparcada.
- **La Travesía y Separados** no cambian.

### El muerto que sale por una ventana

- **Ya se le ve salir por el marco.** Antes aparecía de golpe en la acera.

### El golpe con el bate

- **El bate golpea de arriba abajo, a dos manos.** Quieto y andando lo lleva en la derecha; la izquierda sube al mango al golpear.
- **Su estela** es un arco vertical al lado del muerto.
- **Las demás armas** golpean como antes.

### El Almacén en el Duo

- **Se ven tres filas de características,** en vez de una.
- **«Aplicar» va en la línea de «Tablero de habilidades»,** y los puntos del tablero, en gris.

## Pendiente

- **Visto con la app, a uno y a dos:**
  - la escuadra delante de La Lata, la subida y la salida marcha atrás, a dos, en un pueblo;
  - el mapa nuevo, con la ficha en su columna y el camino recorrido más claro;
  - «Aplicar» en el mapa y en el Almacén. A dos, el compañero solo ve lo aplicado;
  - una partida de la 0.14.27 guardada a mitad de parada: se abre y se acaba;
  - cargar: 6 de 8 con la escuadra a la vista y 9 de 11 con la escuadra oculta;
  - el bate en la mano derecha, su panel y los dos golpes de «Dos manos».
- **Visto en parte:** dos salidas de frente (una ciudad y un camping); un claro del camping, sin el final en el borde; La Lata que se desvanece aparcada, sin las puertas ni el fundido.
- **Sin ver aún en la app:** el muerto que sale por una ventana; las puertas de La Lata al subir; el bate andando y agachado, y un golpe fallado; lo que pide el «+» en su esquina; la ficha de una parada al pasar el puntero.
- **Sin ver en ningún sitio:**
  - el mapa, el Almacén y «Aplicar» en el iPhone y en el Duo de verdad: las fotos son del laboratorio, con el tamaño del Duo. Tampoco lo que tarda en abrirse el mapa en el Duo;
  - cuatro de los seis claros del camping y cuatro de las seis salidas de frente;
  - la furgoneta, el camión y la moto con el arranque nuevo, el atropello marcha atrás y la noche.
- **El muerto más cercano al empezar** se midió antes de los dos últimos cambios de La Lata (salir de frente y abrir el hueco).

## Lo que sigue sin arreglar

- **Entre vuestros dos Mac solo se entra en un sentido:** cuando aloja Arturo, a Ana le sale la partida, pero no entra. Para saber la causa hacen falta los `red.log` de los dos Mac, el que aloja y el de Ana. Están en Finder › Ir › Ir a la carpeta… › `~/Library/Application Support/Bastion-Unity/Bastion/`. Mandadlos, con la hora del intento y si alguno iba por cable.
- **En un camping, La Lata sale de frente con una silla plegable pegada al morro** y puede que pase por encima.
- **La bajada del bate queda tapada** por la espalda y la mochila del soldado. Se ve el bate arriba y la estela.
- **En el Duo, la tarjeta de una parada tapa la parada de al lado** mientras está abierta.
- **En el Duo, el dibujo del mapa acaba en recto** a un poco de los bordes.
- Lo demás pendiente sigue como en las notas de la 0.14.23.

## Descargas

| Archivo | Para |
|---|---|
| `Bastion-0.14.28-mac.zip` | Mac con Apple Silicon o con Intel: es la misma app para los dos |

## Avisos

- **Solo para Mac.**
- **Los dos jugadores, con la 0.14.28:** con la 0.14.27 no se puede jugar juntos.
- **En el Mac,** la app se llama «Bastion 0.14.28» y no sustituye a la 0.14.27. Borrad las versiones viejas: con varias, el Mac puede dejar a la nueva sin red local. En Ajustes del Sistema → Privacidad y seguridad → Red local, activad «Bastion 0.14.28».
