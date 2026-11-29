# Notas de la 0.14.23

Texto de Lore para la 0.14.23. Lo pidió Producto el 29/11. Sin commit.

**Qué lleva:**
- las siete notas de Arturo del PDF «Notas_Bastion» (cuadros 221, 222 y 224): el sistema de características y habilidades, el humo, la flecha al señalar, la escalera y Personalizar;
- las nueve del informe del 29/11 (cuadro 223).

Va para Mac y, esta vez, también para el iPhone de Arturo (cuadro 225).

**Fuentes:**
- `producto/notas-2026-11-29-e/PLAN.md` y `-f/PLAN.md`;
- el contrato `gameplay/notas-29-11/CONTRATO-0.14.23.md`, con lo elegido en el cuadro 222;
- `producto/RUNS.md`, cuadros 221 a 225;
- `producto/ENTREGA-0.14.23-gameplay.md`, `-ui.md` y `-arte.md`;
- las notas de la 0.14.22.

**Lo de Lore, en el árbol y sin commit:**
- los textos del sistema nuevo: el glosario (fuera «Barras» y «Rozadura»; entran los dos tipos de puntos), la defensa en %, la ayuda de cada fila de la hoja, el registro al acabar una parada y Entrenamiento;
- los del humo, la flecha en Controles, la ayuda de «Ropa con el color del jugador» y la pregunta de «Tirar» en singular y en plural;
- los nombres que pidió Gameplay: «Contener el aliento», y Cintura, Anguila y Reflejos con esquiva.

**Sin probar, para Producto:**
- **Nada se ha visto en la app.** UI y Arte, en sus laboratorios; Gameplay, en sus pruebas (1789 de 1789).
- **UI no ha visto:**
  - pulsar «+» desde la Base en una partida real (sí en el mapa: 55 → 59);
  - «DEFENSA −N» en el combate;
  - las ayudas al pasar el cursor;
  - la flecha con un ratón de verdad y con el dedo;
  - las propuestas a dos con el reloj y los botones;
  - Esc en el turno del otro;
  - todo lo que pide dos apps.
- **Arte no ha visto:**
  - el humo al salir y al deshacerse;
  - el humo de noche, dentro de un edificio y con «Ojos en el humo»;
  - «Parada superada» sin la rejilla;
  - la figura quieta con pistola o sin arma.
- **La dificultad, sin medir:** Bots no ha pasado sus bancos, y sus bots aún no gastan puntos.
- **Red** no había entregado su parte al escribir esto: la build del iPhone, y que su plazo de 30 s no acepte sola ninguna propuesta mientras haya dos.
- **Las dos propuestas a la vez,** en el motor (`TwoWaysTests`). UI no las ha dibujado juntas al escribir esto: sin ver.
- **La salud guardada con un chaleco de antes** puede pasar del máximo nuevo, pero el combate la recorta (`RunFights.cs:119`) y UI no enseña más del máximo. Por eso no va en las notas.

Es para Arturo y Ana: cuenta qué cambia al jugar. Producto completa al publicar lo que va entre [corchetes]: el commit. Desde «Título» hasta el final es el texto de la release, con el formato de [NOTAS-UNITY.md](NOTAS-UNITY.md).

---

**Título:** Bastion 0.14.23: puntos en vez de barras, defensa en % y humo que tapa

Versión 0.14.23 (commit [commit]). Vuestras notas del 29/11:
- los soldados crecen con puntos, no con barras;
- los chalecos dan blindaje, y la defensa quita un % del daño;
- una sola vista, «Base», con las características;
- ya no se recluta;
- el humo tapa la vista;
- se señala con una flecha;
- y las nueve del informe.

Para Mac y, esta vez, también para el iPhone de Arturo.

## Partidas guardadas

- **La partida de la 0.14.22 sigue en la 0.14.23.**
- **Lo comprado en el tablero se queda,** y los puntos de habilidad, gastados o no.
- **Cada barra llena pasa a ser 1 punto de característica por gastar.** Lo que sumaban las barras se quita.
  - Un soldado con 6 barras y +8 de puntería se queda en 55, con 6 puntos por gastar. Con 2 de ellos en puntería, vuelve a 62.
  - Lo de una barra a medio llenar se pierde.
- **Una partida guardada a mitad de un combate** lo acaba con lo de antes y gana los puntos nuevos al terminarlo.
- **Los chalecos y las casillas** pasan solos a los números nuevos.

## Novedades de la 0.14.23

### Puntos en vez de barras

- **Fuera las seis barras:** ya no se sube haciendo cosas.
- **Al cumplir el objetivo de una parada,** cada soldado que ha luchado y sigue vivo gana:
  - 2 puntos de habilidad, para el tablero;
  - 5 puntos de característica.

  También el que vuelve en la Camilla. Cumplir el objetivo es ganar el combate: en un Saqueo, salir en La Lata; en el jefe, matarlo.
- **Premios por cómo acaba la parada,** a cada uno:
  - la escuadra suma 8 bajas o más: +1 punto de habilidad;
  - nadie os ha descubierto: +1 punto de habilidad;
  - no ha caído nadie: +2 puntos de característica.
- **No ganan nada:** los que se quedaron en la base, nadie si no se cumple el objetivo, y el Trueque y el Refugio, que no son combates.
- **Lo que se gana sale en «Parada superada»,** bajo cada soldado, y en el registro: «Objetivo cumplido: cada soldado que ha luchado gana 2 puntos de habilidad y 5 de característica».
- **Los rangos, cada 10 puntos de habilidad gastados** (antes, cada 5). Veterano y su tercera acción llegan con 30 gastados.
- **Entrenamiento:** quien se une llega con 1 punto de habilidad y 1 de característica por gastar por cada nivel.

### Las características

- **Nueve:** puntería al disparar, puntería cuerpo a cuerpo, crítico, esquiva, defensa, voluntad, suerte al registrar, salud y movimiento.
- **Cada punto sube la que elijáis,** fuera del combate y de uno en uno. No se devuelven.
- **Cada punto sube menos que el anterior,** y nunca se llega al tope. La puntería:

  | Puntos | 0 | 1 | 5 | 10 | 20 | Tope |
  |---|---|---|---|---|---|---|
  | Puntería | 55 | 59 | 68 | 73 | 78 | 85 |
  | Defensa | 0 % | 5 % | 17 % | 24 % | 30 % | 40 % |

- **La salud y el movimiento van de uno en uno:** la salud sube 1 con 1 punto, 2 con 3 y 3 con 5; el movimiento, 1 con 1 punto y 2 con 4.
- **Las acciones no se suben con puntos.** La tercera llega con el rango.
- **Las casillas del tablero suman su número encima** de lo que dan los puntos.

### Blindaje y defensa

- **Los chalecos dan blindaje, no salud:** el antibalas, +1; el de placas, +2. Antes, +2 y +4 de salud.
- **El blindaje solo lo da el equipo:** ninguna casilla lo da.
- **La defensa quita un % del daño de cada golpe:** disparos, golpes, mordiscos y explosiones.
  - Se quita después del blindaje. El fuego y las caídas, no.
  - Como mucho, 75 %.
  - En combate, sobre el herido sale «DEFENSA −N».
- **Ya no hay rozaduras.**
- **La esquiva no cambia:** te dan menos veces.
- **«Cubrirse»:** +30 de esquiva y +25 % de defensa.

### El tablero

- **Pasan a dar defensa:** Muralla, Duro de pelar y Roca, +10 %. Antes, +1 de blindaje.
- **Las de defensa, en %:**
  - Atrincherado, +15 %, y Baluarte, +25 %;
  - Sombra, +5 de esquiva y +3 %;
  - Fondista, +1 de salud y +3 %.
- **Pasan a dar esquiva:** Paso al lado y Reflejos, +3; Cintura y Anguila, +5.
- **«Sin rozaduras» se llama ahora «Contener el aliento»:** +10 de puntería con el arma larga.

### La vista «Base»

- **Almacén y Soldados, en una sola pestaña,** «Base».
  - A la izquierda, el almacén y, debajo, lo equipado y la mochila del soldado elegido.
  - A la derecha:
    - los retratos;
    - la salud, el movimiento, las acciones y el blindaje, a trozos;
    - las características, cada una con su barra hasta su tope («55 % de 85»);
    - el tablero de habilidades.
- **Cada característica:**
  - un «+» para gastar un punto;
  - lo que añaden las casillas y el equipo, en verde;
  - un tramo punteado con lo que daría el punto siguiente.
  - Su ayuda dice qué hace, de dónde sale la cifra y cuánto daría un punto más.
- **En el mapa de la expedición:** bajo «Tablero de habilidades», «Características» cambia lo equipado por la hoja, y «Equipo» vuelve.
- **Ya no se recluta:** fuera «Reclutar». Los soldados nuevos se unen en las paradas.
- **Fuera Personalizar:** la figura ya no lo abre. Los soldados ya personalizados conservan su nombre y sus colores.
- **Fuera el cuadro «TIRAR»** de debajo del almacén. Para tirar algo, se elige la cosa y se pulsa «Tirar»: «¿Tirar 3 granadas? Se pierden.».

### El humo

- **Tapa la vista,** ni de fuera a dentro ni de dentro a fuera. Dentro de la misma nube, tampoco.
- **Al lado sí se ve:** se le puede pegar o disparar; los disparos, con −20 si está dentro.
- **No se dispara a quien no se ve.** La vigilancia no salta a través del humo. Los enemigos no ven al de dentro, pero lo oyen.
- **Las granadas pasan por encima,** como antes.
- **Dura dos turnos,** con radio 2, como antes. Ahora se ve: una nube gris sobre la zona.
- **«Ojos en el humo»** ve a través y dispara sin el −20.

### Señalar

- **Arrastrando sale una flecha,** desde donde se pincha hasta donde se suelta. Para decir hacia dónde ir.
  - Con el ratón: Mayús + clic, o el clic de la rueda, sin soltar.
  - Con el dedo: mantener en el suelo y arrastrar.
  - La tecla P sigue marcando un punto.
- **Si la señal del compañero cae fuera de tu pantalla,** sale una flechita de su color en el borde, hacia ella, con su nombre.

### A dos

- **Las propuestas de parada no parpadean:**
  - la ruta, en el color de quien la propone;
  - la parada, resaltada;
  - y encima, «Aceptar» y «Rechazar».

  Ninguna otra propuesta parpadea, tampoco «TE ESPERAN».
- **Cada uno puede proponer su parada a la vez,** con las dos rutas, cada una en su color.
  - Gana la primera que el otro acepte, y la otra se va con ella.
  - Un «Rechazar» solo quita esa; retirar la tuya deja la del otro.
  - Proponer la misma parada que el otro es aceptar la suya.
  - Con dos abiertas, ninguna se acepta sola al acabarse el tiempo.
- **Cada uno ve solo su cursor.** Quedan las señales, la flecha y el soldado elegido del otro.
- **Esc en el turno del otro** abre tu menú, pero la partida sigue.

### En pantalla

- **En el último peldaño de una escalera** se ve ya la planta a la que se sube.
- **Las armas equipadas, en silueta blanca.** Los nombres de las fichas salen al pasar el cursor.
- **Desde la planta de arriba,** se ordena el salto pinchando la casilla de la calle, sin cambiar de planta.
- **El botín de «Parada superada», en dos filas:** arriba, suministros, cargadores y flechas; debajo, los objetos, cada uno con su cantidad, también «1».
- **La rejilla del suelo,** solo en el combate.
- **El soldado de la vista ya no se desliza:** respira y, de vez en cuando, mira a un lado.

## Pendiente

- **Sin ver aún en la app:** todo lo de arriba, también a dos.
- **La dificultad:** con los puntos, los soldados crecen más que con las barras, y el juego será más fácil desde el segundo capítulo.
  - Tras el primer capítulo, un soldado puede llevar 25 o 30 puntos de característica.
  - Veterano llegará en el segundo capítulo.
  - Está sin medir. Si sobra, se bajan los topes o los 5 puntos; decidnos lo que notéis.

## Lo que sigue sin arreglar

- **Entre vuestros dos Mac solo se entra en un sentido:** cuando aloja Arturo, a Ana le sale la partida, pero no entra.
  - La sala dice si el cortafuegos del Mac la cierra.
  - Cada intento queda escrito en `red.log`. Si os pasa, mandad el `red.log` de los dos (en el Mac, `~/Library/Application Support/Bastion-Unity/Bastion/`).
- **Lo que más sospechamos:** desde la 0.14.8 cada versión se queda en Aplicaciones junto a las anteriores, y con varias copias el Mac puede dejar a la nueva sin «Red local». Antes de probar, en los dos Mac: borrad todos los Bastion menos el 0.14.23, mirad que esté activado en Ajustes del Sistema › Privacidad y seguridad › Red local, y probad los dos por wifi.
- **Unirse no se ha probado entre dos ordenadores:** las pruebas se han hecho con las dos apps en el mismo ordenador.
- **Algún camino** puede pasar aún por encima de una parada que no es suya: quedan 6 de cada 32.000. Si veis uno, mandad la captura.
- **El superviviente sin plaza, al irse,** desaparece sin andar.
- **Puede quedar alguna parada sin motivo al andar:** se ha quitado la del grupo que no se ve, pero no se han medido las de las puertas, el fuego, las caídas, los objetos y los supervivientes a mitad de una marcha. Si lo veis, apuntad dónde.
- **En el plano corto de un golpe junto a un muro de fuera,** la cámara puede salir un instante al otro lado. En la escalera ya no: ahí corta.
- **La ficha del combate** sigue con los iconos de antes (las flechas «»»» van con la defensa) y sin las características nuevas.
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
- **La sincronía vertical con la pantalla dormida,** o apagada al momento con una esquina activa, está sin probar.

## Descargas

| Archivo | Para |
|---|---|
| `Bastion-0.14.23-mac.zip` | Mac con Apple Silicon o con Intel: es la misma app para los dos |

## Avisos

- **Solo para Mac:** mientras juguéis en dos Mac, no sale versión para Windows.
- **Los dos jugadores, con la 0.14.23:** con la 0.14.22 no se puede jugar juntos.
- **En el Mac,** la app se llama «Bastion 0.14.23» y no sustituye a la 0.14.22. Borrad las versiones viejas, como «Bastion 0.14.22»: con varias, el Mac puede dejar a la nueva sin red local. Las partidas y los ajustes son los mismos. Si teníais la vieja en el Dock, poned la nueva.
- **En el iPhone de Arturo,** esta vez también va la 0.14.23: os la instalamos nosotros, por cable y sin abrirla. Con la cuenta de Apple gratuita, caduca a los 7 días; después hay que instalarla otra vez. En el iPad, la app se instala desde Xcode. No hay versión para Linux ni para el navegador.
- **Firma:** *ad hoc*. La primera vez que se abre cada versión, Ajustes del Sistema → Privacidad y seguridad → «Abrir igualmente».
- **En el Mac, para jugar a dos:** en Ajustes del Sistema → Privacidad y seguridad → Red local, activad «Bastion 0.14.23». Si salen otras, borradlas.
- **Cortafuegos del Mac:** con cada versión, el Mac vuelve a preguntar si la app puede aceptar conexiones entrantes y si puede buscar en la red local: «Permitir» en los dos.
- **Para jugar,** mejor enchufado y sin modo de bajo consumo.
