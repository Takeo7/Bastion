# Notas de la 0.14.18

Texto de Lore para la 0.14.18. Lo pidió Producto el 28/11. Corto. Sin commit.

**Qué lleva:**
- las 16 notas del tercer PDF del 28/11 (portada, menús, partidas guardadas, empezar, Ajustes);
- la tecla «Disparar» (cuadro 202);
- la primera etapa en individual con un solo soldado, que es más difícil (cuadro 203: «Dejarlo duro»);
- la partida en solitario, solo en el propio ordenador.

Sale solo para Mac (cuadro 201).

**Fuentes:**
- `producto/notas-2026-11-28-b/PLAN.md`;
- `producto/ENTREGA-0.14.18-gameplay.md`, `-red.md`, `-ui.md` y `-lore.md`;
- `producto/RUNS.md` (cuadros 201 a 203);
- las notas de la 0.14.17.

**Lo de Lore, en el árbol y sin commit:**
- las frases del selector de partidas (`Lore.SavesText`) y de las pestañas de Ajustes;
- fuera la bienvenida de la base (`Lore.Premise`).

**Sin probar, para Producto:**
- **Nada se ha visto en la app.**
- **UI no ha visto:**
  - el selector con partidas de verdad, ni renombrar y borrar pulsados;
  - el menú de «Disparar» abierto;
  - volver al inicio desde una partida individual (nota 9) ni el contador de FPS en la base (nota 13): solo compilados;
  - Ajustes al 130 %.
- **Red no ha visto:** la partida de hoy pasando a su lista en el Mac de Arturo, el solitario solo en el propio ordenador, ni lo que tarda en leerse la lista.
- **La dificultad de la primera etapa** está medida con el bot, no jugada.

Es para Arturo y Ana: cuenta qué cambia al jugar. Va para Mac; lo del iPhone y el iPad, para la app que Arturo instala desde Xcode. Producto completa al publicar lo que va entre [corchetes]: el commit. Desde «Título» hasta el final es el texto de la release, con el formato de [NOTAS-UNITY.md](NOTAS-UNITY.md).

---

**Título:** Bastion 0.14.18: varias partidas, menús y Ajustes nuevos

Versión 0.14.18 (commit [commit]). Las notas de vuestro tercer PDF del 28/11. Hasta 5 partidas guardadas en cada modo, con su nombre y su fecha. «Nueva partida» entra directa en la primera etapa, y en individual con un solo soldado. Además, los menús, más cortos; Ajustes, por pestañas y con «Controles»; y una sola tecla para disparar. Solo para Mac.

## Partidas guardadas

- **Vuestra partida de la 0.14.17 pasa a la lista** la primera vez que abrís la 0.14.18:
  - si tiene dos plazas, a la de multijugador, con vuestros nombres;
  - si no, a la de solitario.
- **Se copia, no se mueve:** si abrís después una versión vieja, sigue con la suya, pero lo que juguéis allí ya no entra en la lista.
- **Una partida sin nada con que seguir** (sin campaña, o acabada) no entra.

## Novedades de la 0.14.18

### Varias partidas guardadas

- **«Continuar» abre la lista de partidas,** en individual y en multijugador. Cada una lleva su nombre y cuándo se jugó: «Hoy, 21:40», «26 de noviembre, 18:30». Al pulsarla, se sigue.
- **El nombre:**
  - por defecto, a dos, quienes jugaron la última vez («Arturo y Ana»); en solitario, «Partida 3»;
  - «Renombrar» le pone otro; vacío, vuelve al de por defecto.
- **«Borrar»** pregunta antes. Se borra para siempre.
- **Hasta 5 partidas en cada modo.** «Nueva partida» añade una. Con 5, abre la lista con «Ya hay 5 partidas guardadas en solitario. Borra una para empezar otra.».
- **En la sala, la lista es de quien aloja.** Quien se une ve solo «Continuar», que sigue la partida que el otro tiene abierta.

### Empezar una partida

- **«Nueva partida» entra directa en la primera etapa,** sin «Elegir soldados» ni «Partir». Entra en la etapa de la primera fila de la que salen más caminos.
- **En individual, con un solo soldado** (antes, dos); los otros tres quedan en la base. A dos, uno cada uno, como antes.
- **Es más difícil, y se queda así.** Con el bot, la primera etapa se gana 17 veces de 30 en Medio (antes, 26) y 13 de 30 en Difícil (antes, 20). Si cae ese soldado, la partida sigue: quedan los de la base.
- **Fuera la bienvenida de la base,** «El claro», con su «Entendido».
- **En individual no se pide el nombre:** «Nueva partida» pide solo el nivel, y «Continuar», nada. En multijugador se pide como siempre.
- **La partida en solitario va solo en vuestro ordenador.** Nadie más puede entrar, y el Mac no pregunta nada de la red. A dos se juega desde «Multijugador».
- **Si el compañero entra con la expedición en marcha,** uno de sus soldados se suma a ella y juega desde el siguiente combate. Con un solo soldado fuera no hay mitad que darle.

### La portada

- **El título es vuestro dibujo de «BASTION»,** tal cual.
- **Las letras del menú, sin textura,** también la elegida.
- **El velo sigue la diagonal de la sombra** de vuestra imagen, recto hasta abajo; antes se cortaba hacia la mitad. El tono no cambia.
- **Fuera el aviso de la campaña anterior** que salía sobre «Nueva partida».

### Los menús

- **En «Multijugador»:**
  - «Continuar» va sin las dos líneas de debajo;
  - fuera «Escaramuza»;
  - «Ir al inicio» pasa a «Volver».
- **El menú de pausa:**
  - fuera «Salir» y la línea «Quien juegue contigo…»;
  - «Volver al menú principal» pasa a «Menú principal».

  En una partida individual lleva a la pantalla de inicio, no a «Multijugador».
- **En la base, el contador de FPS** va debajo de «Menú», sin taparlo.

### «Disparar»

- **Una sola tecla, la primera de la barra** (Espacio). Si el soldado lleva arma principal y pistola, al pulsarla salen las dos por su nombre, como en Vigilancia. Con una sola, dispara esa.
- **Fuera la tecla aparte de la pistola:** las demás suben un número.

### Ajustes

- **Como vuestra maqueta,** con el filete claro y cuatro pestañas: Partida, Sonido, Pantalla y Controles. Sin «Red».
- **«Controles»** es para consultar las teclas; no se cambian. Sale también en el inicio y en la base.
- **Distinto de la maqueta:**
  - no hay «Modificador de dificultad», porque el nivel se elige al empezar;
  - no hay subtítulos dentro de cada pestaña;
  - el modo de pantalla, la resolución y el límite de FPS son opciones en fila, no desplegables;
  - las filas se llaman como hasta ahora.

## Pendiente

- **Sin ver aún en la app:** todo lo de arriba, también a dos; el iPhone y el iPad.

## Lo que sigue sin arreglar

- **Entre vuestros dos Mac, la conexión aún no llega, y la causa sigue sin conocerse:** sin VPN, sin Tailscale y sin cortafuegos falla igual. Cada intento de unirse queda escrito en `red.log`, con su motivo y la red de cada uno. Si os pasa, mandad el `red.log` de los dos (en el Mac, `~/Library/Application Support/Bastion-Unity/Bastion/`).
- **Lo que más sospechamos:** desde la 0.14.8 cada versión se queda en Aplicaciones junto a las anteriores, y con varias copias el Mac puede dejar a la nueva sin «Red local». Antes de probar, en los dos Mac: borrad todos los Bastion menos el 0.14.18, mirad que esté activado en Ajustes del Sistema › Privacidad y seguridad › Red local, y probad los dos por wifi.
- **Unirse no se ha probado entre dos ordenadores:** las pruebas se han hecho con las dos apps en el mismo ordenador.
- **Si quien empezó la partida tiene dos soldados y los dos están en la escuadra,** al entrar el otro con la expedición en marcha se le sigue prestando uno, como antes.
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
- **La dificultad** se ajusta jugando: apuntad lo que notéis en cada nivel.
- **La sincronía vertical con la pantalla dormida,** o apagada al momento con una esquina activa, está sin probar.

## Descargas

| Archivo | Para |
|---|---|
| `Bastion-0.14.18-mac.zip` | Mac con Apple Silicon o con Intel: es la misma app para los dos |

## Avisos

- **Solo para Mac:** mientras juguéis en dos Mac, no sale versión para Windows.
- **Los dos jugadores, con la 0.14.18:** con la 0.14.17 no se puede jugar juntos.
- **En el Mac,** la app se llama «Bastion 0.14.18» y no sustituye a la 0.14.17. Borrad las versiones viejas, como «Bastion 0.14.17»: con varias, el Mac puede dejar a la nueva sin red local. Las partidas y los ajustes son los mismos. Si teníais la vieja en el Dock, poned la nueva.
- **En el iPhone y el iPad,** la app se instala desde Xcode. No hay versión para Linux ni para el navegador.
- **Firma:** *ad hoc*. La primera vez que se abre cada versión, Ajustes del Sistema → Privacidad y seguridad → «Abrir igualmente».
- **En el Mac, para jugar a dos:** en Ajustes del Sistema → Privacidad y seguridad → Red local, activad «Bastion 0.14.18». Si salen otras, borradlas.
- **Cortafuegos del Mac:** con cada versión, el Mac vuelve a preguntar si la app puede aceptar conexiones entrantes y si puede buscar en la red local: «Permitir» en los dos.
- **Para jugar,** mejor enchufado y sin modo de bajo consumo.
