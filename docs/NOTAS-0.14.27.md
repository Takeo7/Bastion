# Notas de la 0.14.27

Texto de Lore para la 0.14.27 (5/12). Sin commit.

**Qué lleva:**
- de las notas de Arturo del 5/12, las que quedaron fuera de la 0.14.26: N11 (segunda arma), N12 (dos manos) y N18 (niveles de los objetos);
- los seis únicos;
- lo elegido en los cuadros 237 y 240 a 248.

**Fuentes:**
- los partes `producto/ENTREGA-0.14.27-*.md` de Gameplay, UI, Arte, Bots y Lore;
- los cuadros 237 a 248 en `producto/RUNS.md`;
- `lore/MENSAJE-DE-PRODUCTO-0.14.27-notas.md`.

**Para Producto, antes de publicar:**
- **Los números de cada nivel no están en los partes.** Lo que da cada nivel, los precios y lo de subir un nivel en armerías, alijos y tiendas militares salen de la propuesta A aprobada en el cuadro 237 (`producto/PROPUESTAS-N18-niveles-gameplay.md`) y del mensaje de Gameplay a UI (`ui/MENSAJE-DE-GAMEPLAY-0.14.27-n11-n12-n18.md`). Coinciden con `Tiers.cs` y `RunLoot.cs`. Lo que sale en cada capítulo está también en el parte de Bots. El rasgo «no se desgasta» de la propuesta no está: Gameplay lo cambió por «Ignora 1 de blindaje» (en las expediciones nada se desgasta).
- **Las habilidades de pistola que no valen con la segunda arma** salen del mismo mensaje de Gameplay a UI.
- **Las únicas puestas en el equipo,** en silueta blanca con la franja roja: es el cuadro 248, que UI dejó hecho a las 23:21.
- **«Pendiente» está vacío,** para que lo rellenes con lo no visto.
- **«Lo que sigue sin arreglar»** es lo mismo de la 0.14.26: ningún parte dice que la 0.14.27 lo arregle.
- **Fuera de las notas:** El Carnicero colgado del cinto (cuadro 247, «Como está») y el premio del jefe sin pantalla (cuadro 243, «No, como está»). Esto último va contado en una línea, para que se sepa dónde mirar.

---

**Título:** Bastion 0.14.27: objetos por niveles, seis únicos, segunda arma y dos manos

Versión 0.14.27 (commit [commit]). Son las tres notas de Arturo del 5/12 que faltaban. Las armas y los chalecos tienen ahora un nivel, que se ve por el color, y hay seis objetos únicos, cada uno con su regla y su aspecto. En el borde del tablero, dos habilidades nuevas: llevar una segunda arma larga en el hueco de la pistola, o un arma cuerpo a cuerpo en cada mano.

## Partidas guardadas

- **La partida de la 0.14.26 sigue en la 0.14.27.**
- **«Ojo de águila» y «Sin dudar» salen del tablero.** Quien tenía alguna recupera sus 3 puntos al cargar la partida.
- **Lo que ya llevabais es corriente,** sin nivel. Los niveles salen desde el siguiente botín.

## Novedades de la 0.14.27

### Niveles de los objetos

- **Tienen nivel** las armas que se encuentran o se compran (no el cuchillo) y los chalecos. No lo tiene lo que se gasta (el cinturón, las medicinas, los cargadores y las flechas), ni los accesorios.
- **El nivel se ve por el color** de la franja de arriba de cada ficha: verde, azul, amarillo y, los únicos, rojo. Pasa en el equipo, la mochila, el almacén, el Trueque y el Taller. En la ayuda, el nombre del objeto va en ese color.
- **Los niveles se llaman** «Corriente», «Buena», «Fina», «Rara» y «Única». En el desglose del tiro, el nivel es una pieza con el icono del arma y su número, por ejemplo «+5»; el nombre sale en la ayuda de esa pieza.
- **Lo que da cada nivel** ya va sumado en los números de la ficha:

| Nivel | Armas | Chalecos |
|---|---|---|
| Verde | +5 de puntería | +1 de salud |
| Azul | +5 de puntería y +1 de daño | +2 de salud |
| Amarillo | +10 de puntería, +1 de daño y un rasgo | +2 de salud y +1 de blindaje |

- **El rasgo del amarillo** es uno de estos: «Una bala más en cada cargador.», «+10 de crítico.», «Hace la mitad de ruido.» o «Ignora 1 de blindaje.». Las armas cuerpo a cuerpo, el arco y la ballesta solo pueden llevar el crítico o el blindaje.
- **Cuánto sale de cada nivel** depende del capítulo:

| Capítulo | Blanco | Verde | Azul | Amarillo |
|---|---|---|---|---|
| 1 | 70 % | 25 % | 5 % | — |
| 2 | 50 % | 30 % | 15 % | 5 % |
| 3 | 35 % | 35 % | 20 % | 10 % |

- **Un nivel más arriba** sale lo que hay en la armería de La llave, en el alijo de Saqueadores y en las tiendas militares, hasta amarillo.
- **Precio:** el verde cuesta ×1,5, el azul ×2 y el amarillo ×3. Al venderlo, se da la mitad de eso, como siempre.

### Los seis únicos

- **Son objetos con nombre,** con la franja roja. Llevan lo del amarillo (las armas, +10 de puntería y +1 de daño; el chaleco, +2 de salud y +1 de blindaje) y una regla suya:

| Único | Qué es | Su regla | Aspecto |
|---|---|---|---|
| La Viuda | fusil de cerrojo | +10 de crítico. Sus críticos no hacen ruido. | hueso con vendas negras |
| La Abuela | escopeta recortada | Con dos cartuchos o más, dispara los dos cañones: +2 de daño, y gasta dos. | latón y cereza |
| La Callada | ballesta | +2 de daño. Recargarla no gasta acción. | verde bosque |
| La Chivata | pistola | Abatir con ella devuelve una acción, una vez por turno. | dorada |
| El Carnicero | machete | +15 de puntería y +1 de daño. | acero con filo rojo |
| El chaleco del cabo | chaleco con placas | +1 de salud, y −1 de daño al primer golpe que te llega en cada combate. | de placas, con el cuello rojo |

- **De dónde salen:**
  - **el jefe de cada capítulo** deja uno, además de su arma buena. Entra en la mochila sin aviso: miradla después del jefe;
  - **la armería de La llave** tiene uno 1 vez de cada 4, en el primero de sus muebles que se registra;
  - **el Trueque** ofrece uno 1 vez de cada 6, como sexta mercancía y a ×5.
- **Cada uno sale una vez por partida** como mucho. Si el Trueque lo ofrece y no se compra, puede volver a salir.
- **No se venden.** En el Trueque, uno que lleva un soldado sale en gris: «Eso no se puede cambiar.».
- **Se ven en el soldado,** con su modelo y su color: en la mano, a la espalda, al cinto o en la funda, también en la base. El chaleco va sobre la ropa.
- **En las fichas** salen con su dibujo: la mochila, el almacén, el Trueque, el Taller y la hoja del soldado. En el equipo, las armas puestas siguen en silueta blanca, como todas, con la franja roja.

### Segunda arma

- **Habilidad nueva en el borde de disparar** (anillo 7, 3 puntos), en el sitio de «Ojo de águila».
- **Un arma larga va en el hueco de la pistola,** en vez de ella. El arco y la ballesta no.
- **Se dispara con «Segunda arma»,** en el menú de «Disparar», y tiene su propio cargador. Se recarga con «Recargar», con un cargador de la mochila. Sin arma en la mano, dispara con «Disparar», como la pistola.
- **Si las dos armas se llaman igual,** el menú pone «(segunda arma)» detrás de la segunda: «Fusil de asalto (segunda arma)».
- **No le valen las habilidades de la pistola:** Pistolero, Gatillo fino, Calibre gordo, Manos rápidas y Cara a cara.
- **Cargando a un herido,** el arma principal no se dispara, pero la segunda sí.
- **En la base,** su ficha enseña su disparo, su cargador y sus números, como en combate.

### Dos manos

- **Habilidad nueva en el borde de cuerpo a cuerpo** (anillo 7, 3 puntos), en el sitio de «Sin dudar».
- **Un arma cuerpo a cuerpo va en el hueco de la pistola,** en vez de ella. La motosierra no: pide las dos manos.
- **Cada Tajo da dos golpes.** El segundo solo sale si el primero no abate. Va con el arma de la otra mano y −10 de puntería, y no barre ni llega a dos casillas.
- **En el panel del Tajo** se ve lo que hará el segundo: «Si sigue en pie, otro golpe con el bate: 71 % de impacto y 3–5 de daño.».
- **Hacerse sitio, la vigilancia y el golpe silencioso** siguen dando un golpe.
- **Las animaciones son aún las de una mano:** faltan los clips de Mixamo.

### El anillo 7

- **«Ojo de águila» y «Sin dudar» se guardan** para cuando se rehaga el tablero. Mientras, no están.
- **Las dos casillas nuevas** tienen sus iconos: dos fusiles en diagonal y dos puños con su cuchillo.

### El Trueque

- **Lo que lleva puesto un soldado solo se vende con «Cambiar».** Pulsar otra vez la misma ficha ya no lo vende: la pregunta sigue abierta. Lo de la mochila se vende con un toque, como antes.
- **A veces ofrece un único,** como sexta mercancía.

### Avisos

- **Los avisos buenos que flotan vuelven a ser verdes,** como antes del paso a Unity: las curas, «RECUPERADO», «LIBERADO», los «+1 ACCIÓN», lo que se encuentra (menos las armas), «ARREGLADO», «CON VIDA», «SE UNE», «RESCATADO» y los suministros. Las frases de los soldados siguen en su globo.
- **El número de la cura nace más arriba,** encima de la cruz, y se lee desde el principio.
- **Nuevos:** «LA CHIVATA · +1 ACCIÓN» y «EL CHALECO DEL CABO · −1 DE DAÑO».
- **«IMPLACABLE · +1 ACCIÓN» pasa a «UNO TRAS OTRO · +1 ACCIÓN»,** el nombre de la habilidad.

### El bot

- **El bot con el que medimos** dispara la segunda arma y cambia un arma por otra igual de más nivel.

## Pendiente

- **Visto con la app, a uno y a dos:** los seis únicos pintados en el soldado, también en la app del compañero; los 3 puntos que vuelven de «Ojo de águila» en una partida de la 0.14.26; la segunda arma en el menú de «Disparar» y al apuntar; el Tajo con dos golpes y su línea en el panel; las franjas de nivel en el equipo y el precio por nivel en el Trueque; lo puesto, que ya no se vende al pulsarlo otra vez.
- **Sin ver aún en la app:** las fichas de los únicos en la mochila, el Trueque y la hoja; coger un único de una armería o comprarlo, y el parte final con uno; los avisos nuevos y el número de la cura; «Sin dudar» en una partida vieja; «Recargar» la segunda arma, dos armas iguales y disparar cargando a un herido; el botón «Cambiar».
- **Sin ver en ningún sitio:** los únicos en el iPhone y en el Duo, y los capítulos 2 y 3 con niveles.
- **«Dos manos» y los niveles** se ajustan con lo que notéis al jugar. El bot casi no lleva armas con nivel y no dice cuánto ayudan a una persona.

## Lo que sigue sin arreglar

- **Entre vuestros dos Mac solo se entra en un sentido:** cuando aloja Arturo, a Ana le sale la partida, pero no entra. Para saber la causa hacen falta los `red.log` de los dos Mac, el que aloja y el de Ana. Están en Finder › Ir › Ir a la carpeta… › `~/Library/Application Support/Bastion-Unity/Bastion/`. Mandadlos, con la hora del intento y si alguno iba por cable.
- **La tarjeta de una parada tapa la parada de al lado** mientras está abierta.
- **En el Duo, el dibujo del mapa acaba en recto** a un poco de los bordes.
- Lo demás pendiente sigue como en las notas de la 0.14.23.

## Descargas

| Archivo | Para |
|---|---|
| `Bastion-0.14.27-mac.zip` | Mac con Apple Silicon o con Intel: es la misma app para los dos |

## Avisos

- **Solo para Mac.**
- **Los dos jugadores, con la 0.14.27:** con la 0.14.26 no se puede jugar juntos.
- **En el Mac,** la app se llama «Bastion 0.14.27» y no sustituye a la 0.14.26. Borrad las versiones viejas: con varias, el Mac puede dejar a la nueva sin red local. En Ajustes del Sistema → Privacidad y seguridad → Red local, activad «Bastion 0.14.27».
