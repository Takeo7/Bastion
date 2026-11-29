# Notas de la 0.14.21

Texto de Lore para la 0.14.21. Lo pidió Producto el 29/11 (`lore/MENSAJE-DE-PRODUCTO-0.14.21.md`). Corto. Sin commit.

**Qué lleva:** dos cosas que pidió Arturo tras la 0.14.20:
- el mapa de expedición entero en la pantalla;
- «Nueva partida» abre el mapa con La Lata en la base.

Solo Mac.

**Fuentes:**
- `producto/ENTREGA-0.14.21-ui.md` y `-gameplay.md`;
- `producto/RUNS.md` (29/11, tras la 0.14.20);
- las notas de la 0.14.20.

**Corrige** lo que decían las notas de la 0.14.18 y la 0.14.20: «Nueva partida» ya no entra directa en el primer combate.

**Sin probar, para Producto:**
- **Nada se ha visto en la app.** UI lo ha visto en el editor, en una sala propia: el mapa entero a 1280 × 800, 1920 × 1080 y 2000 × 1125, y una partida nueva.
- **UI no ha visto:**
  - la tarjeta de una parada con el mapa a este tamaño;
  - un Trueque abierto encima;
  - ventanas de menos de 1280 × 800;
  - el camino entero desde el inicio, a dos con el voto, ni tras «PARTIDA PERDIDA».
- **Los caminos:** de 32.022 en 1.200 mapas, 6 aún pasan por encima de una parada que no es suya. Sin mirar uno por uno. El mapa exacto de la captura de Arturo no se ha podido rehacer.
- **Gameplay** no ha repetido la batería entera: sus pruebas y las de red pasan (51 de 51).

Es para Arturo y Ana: cuenta qué cambia al jugar. Va para Mac; lo del iPhone y el iPad, para la app que Arturo instala desde Xcode. Producto completa al publicar lo que va entre [corchetes]: el commit. Desde «Título» hasta el final es el texto de la release, con el formato de [NOTAS-UNITY.md](NOTAS-UNITY.md).

---

**Título:** Bastion 0.14.21: el mapa entero, y se empieza en la base

Versión 0.14.21 (commit [commit]). El mapa de la expedición cabe entero en la pantalla, de la base al jefe. Y «Nueva partida» abre ese mapa con La Lata en la base: la primera parada la elegís vosotros. Solo para Mac.

## Partidas guardadas

- **La partida de la 0.14.20 sigue en la 0.14.21.**

## Novedades de la 0.14.21

### El mapa entero

- **De la base al jefe, sin desplazar,** a cualquier tamaño de ventana. Ocupa todo lo que deja libre el panel de la derecha.
- **Se ajusta a lo ancho y a lo alto por separado:** en una ventana ancha se separan las columnas; en una baja, se juntan las filas. Los iconos y los caminos crecen con la ventana, pero nunca más que en la maqueta. A 1280 × 800 los iconos son algo más pequeños que en la 0.14.20.
- **Los caminos ya no pasan por debajo de una parada que no es suya:** se apartan con una curva. Era lo que parecía un cruce en vuestra captura.
- **El fondo** sigue moviéndose, ahora a pantalla entera.

### «Nueva partida», en la base

- **Abre el mapa de la expedición con La Lata en la base,** al pie del mapa, también tras «PARTIDA PERDIDA». Elegís la primera parada; a dos, se vota en su tarjeta, como las demás.
- **Ya no entra directa en el primer combate,** como decían las notas de la 0.14.18 y la 0.14.20: «el primer nodo» era la base.
- **Sigue sin «Elegir soldados» ni «Partir»:** un soldado por jugador.

## Pendiente

- **Sin ver aún en la app:** todo lo de arriba, también a dos.

## Lo que sigue sin arreglar

- **Entre vuestros dos Mac solo se entra en un sentido:** cuando aloja Arturo, a Ana le sale la partida, pero no entra.
  - La sala dice si el cortafuegos del Mac la cierra.
  - Cada intento queda escrito en `red.log`. Si os pasa, mandad el `red.log` de los dos (en el Mac, `~/Library/Application Support/Bastion-Unity/Bastion/`).
- **Lo que más sospechamos:** desde la 0.14.8 cada versión se queda en Aplicaciones junto a las anteriores, y con varias copias el Mac puede dejar a la nueva sin «Red local». Antes de probar, en los dos Mac: borrad todos los Bastion menos el 0.14.21, mirad que esté activado en Ajustes del Sistema › Privacidad y seguridad › Red local, y probad los dos por wifi.
- **Unirse no se ha probado entre dos ordenadores:** las pruebas se han hecho con las dos apps en el mismo ordenador.
- **Algún camino** puede pasar aún por encima de una parada que no es suya: quedan 6 de cada 32.000. Si veis uno, mandad la captura.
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
| `Bastion-0.14.21-mac.zip` | Mac con Apple Silicon o con Intel: es la misma app para los dos |

## Avisos

- **Solo para Mac:** mientras juguéis en dos Mac, no sale versión para Windows.
- **Los dos jugadores, con la 0.14.21:** con la 0.14.20 no se puede jugar juntos.
- **En el Mac,** la app se llama «Bastion 0.14.21» y no sustituye a la 0.14.20. Borrad las versiones viejas, como «Bastion 0.14.20»: con varias, el Mac puede dejar a la nueva sin red local. Las partidas y los ajustes son los mismos. Si teníais la vieja en el Dock, poned la nueva.
- **En el iPhone y el iPad,** la app se instala desde Xcode. No hay versión para Linux ni para el navegador.
- **Firma:** *ad hoc*. La primera vez que se abre cada versión, Ajustes del Sistema → Privacidad y seguridad → «Abrir igualmente».
- **En el Mac, para jugar a dos:** en Ajustes del Sistema → Privacidad y seguridad → Red local, activad «Bastion 0.14.21». Si salen otras, borradlas.
- **Cortafuegos del Mac:** con cada versión, el Mac vuelve a preguntar si la app puede aceptar conexiones entrantes y si puede buscar en la red local: «Permitir» en los dos.
- **Para jugar,** mejor enchufado y sin modo de bajo consumo.
