# Notas de la 0.14.22

Texto de Lore para la 0.14.22. Lo pidió Producto el 29/11 (`lore/MENSAJE-DE-PRODUCTO-0.14.22.md`). Corto. Sin commit.

**Qué lleva:** las 16 notas de Arturo del 29/11 (cuadros 215, 216, 218 y 219). Solo Mac.

**Fuentes:**
- `producto/notas-2026-11-29-c/PLAN.md`;
- `producto/ENTREGA-0.14.22-gameplay.md`, `-ui.md`, `-arte.md` y `-lore.md`;
- `producto/RUNS.md` (cuadros 215 a 219);
- las notas de la 0.14.21.

**Lo de Lore, en el árbol y sin commit:**
- esquiva, defensa y blindaje, con las frases de Arturo y los nombres intercambiados;
- la estantería de la nave;
- la línea de poner y quitar accesorios.

**Sin probar, para Producto:**
- **Nada se ha visto en la app.**
- **Sin hacer al escribir esto:**
  - UI: arrastrar accesorios al arma en la partida; esperaba el motor de Gameplay;
  - Arte: dibujar las estanterías con algo y sin nada.
- **UI no ha visto:** la vuelta de la cámara a tu distancia, la rueda con un ratón de verdad, ni la munición de la pistola o a cero.
- **Arte no ha visto:** la pistola enfundada con sus accesorios; las ventanas finas en tiendas, en el hospital y en plantas altas; la moto a dos.
- **El sonido:** sin oír (solo medido). El arreglo del Bluetooth está probado con un cambio de salida en el editor, no con unos auriculares de verdad.
- **Bots** no ha medido el silenciador ni las casillas.

Es para Arturo y Ana: cuenta qué cambia al jugar. Va para Mac; lo del iPhone y el iPad, para la app que Arturo instala desde Xcode. Producto completa al publicar lo que va entre [corchetes]: el commit. Desde «Título» hasta el final es el texto de la release, con el formato de [NOTAS-UNITY.md](NOTAS-UNITY.md).

---

**Título:** Bastion 0.14.22: esquiva y defensa, accesorios en la partida y silenciador

Versión 0.14.22 (commit [commit]). Vuestras notas del 29/11:
- esquiva y defensa, explicadas en una frase y con el nombre al revés;
- el silenciador ya no hace ruido;
- los accesorios se ponen y se quitan en la partida, también en la pistola;
- las estanterías de la nave se registran;
- a dos, quien no tiene soldados no tiene turno.

Solo para Mac.

## Partidas guardadas

- **La partida de la 0.14.21 sigue en la 0.14.22.** Los accesorios que ya llevan vuestras armas se quedan.

## Novedades de la 0.14.22

### Esquiva, defensa y blindaje

- **Una frase cada una,** con la cifra del soldado:
  - **Esquiva:** «Te dan menos veces. −10 a la puntería de quien te ataca.»
  - **Defensa:** «Te duele menos. 20 % de recibir solo medio daño cuando te dan.»
  - **Blindaje:** «Cada golpe te hace menos daño. −1 de daño a cada golpe que te llega.»
- **Los nombres, al revés que antes:** lo que se llamaba defensa es ahora esquiva, y al revés. Las reglas y las cifras no cambian. Forma física da defensa; «Cubrirse», +30 de esquiva y +50 de defensa.
- **Cinco casillas del tablero dan ya lo que dice su nombre,** con cifras que valen parecido:
  - Escurridizo, +5 de esquiva; Ágil, +3; Esquivo, +10;
  - Atrincherado, +30 de defensa; Baluarte, +50.
- **Fuera la línea «Vale contra disparos…»** de debajo: cuanto más corto, mejor.

### Accesorios

- **En la partida, en vuestro turno y sin gastar acciones:** se arrastra un accesorio de la mochila al arma principal o a la pistola, y se quita a la mochila si cabe. Lo cambiado se queda en el arma al volver.
- **Un arma lleva todos los accesorios que queráis,** uno de cada tipo. Antes, dos.
- **La pistola admite mira** (+10 a sus disparos) **y silenciador,** y se ven en ella. Culata y cargador ampliado, no.
- **El silenciador ya no hace ruido:** ni el disparo ni la vigilancia. Antes, la mitad.
- **Al quitar el cargador ampliado,** el arma se queda con las balas que le caben.
- **La munición, en la ficha del arma:** una bala y el número, en rojo a cero.

### La nave

- **Sus estanterías se registran una a una,** como los muebles de la comisaría y el hospital. Solo un cuarto tiene algo: suministros, un cargador, algo para el cinturón o algún accesorio. La nave ya no se registra entera; la oficina del encargado y las taquillas, sí.
- **Registrándolo todo,** una nave da de 64 a 122 §. Para comparar: la comisaría da unos 420, y el hospital, unos 270.

### A dos

- **Quien no tiene soldados no tiene turno:** empieza el que los tiene, y el mando no pasa por el otro ni se le espera. Si el que tiene soldados se va, el otro manda los suyos, como antes.
- **El superviviente reclutado** va a quien tenga menos soldados vivos. Si tenéis los mismos, a quien le habló.

### En pantalla

- **La cámara vuelve a la distancia que dejasteis con la rueda** al acabar cada acción, sea de quien sea. La rueda va casi el doble de rápido.
- **El mapa de expedición, sin deformar:** con las proporciones de la maqueta, centrado y con hueco a los lados.
- **Lo equipado, en tres filas de dos** también en pantallas grandes. A 2000 × 1125 salía en una columna.
- **Con las paredes bajadas,** el tramo con ventana es más fino que el muro, y se ve dónde hay ventanas.
- **Al montar en la moto** ya no se pone todo el escenario gris.

### El sonido

- **El ambiente, mucho más bajo y sin onda:** 12 dB menos y casi sin vaivén.
- **Con auriculares Bluetooth:** si la salida de sonido cambia con el juego abierto, la mezcla se rehace una vez y deja de entrecortarse. Lo que sonaba en ese momento se corta, y la música vuelve a empezar.

## Pendiente

- **Sin ver aún en la app:** todo lo de arriba, también a dos.
- **El sonido con unos auriculares Bluetooth de verdad:** sin oír. Si vuelve a entrecortarse, decidnos con qué lo oíais y cuándo empezó.
- **Las oficinas** no tienen estanterías: sus muebles altos son archivadores. Hacerlos registrables quitaría el registro entero de casi todos los despachos; si lo queréis, decídnoslo.

## Lo que sigue sin arreglar

- **Entre vuestros dos Mac solo se entra en un sentido:** cuando aloja Arturo, a Ana le sale la partida, pero no entra.
  - La sala dice si el cortafuegos del Mac la cierra.
  - Cada intento queda escrito en `red.log`. Si os pasa, mandad el `red.log` de los dos (en el Mac, `~/Library/Application Support/Bastion-Unity/Bastion/`).
- **Lo que más sospechamos:** desde la 0.14.8 cada versión se queda en Aplicaciones junto a las anteriores, y con varias copias el Mac puede dejar a la nueva sin «Red local». Antes de probar, en los dos Mac: borrad todos los Bastion menos el 0.14.22, mirad que esté activado en Ajustes del Sistema › Privacidad y seguridad › Red local, y probad los dos por wifi.
- **Unirse no se ha probado entre dos ordenadores:** las pruebas se han hecho con las dos apps en el mismo ordenador.
- **Algún camino** puede pasar aún por encima de una parada que no es suya: quedan 6 de cada 32.000. Si veis uno, mandad la captura.
- **El superviviente sin plaza, al irse,** desaparece sin andar.
- **Puede quedar alguna parada sin motivo al andar:** se ha quitado la del grupo que no se ve, pero no se han medido las de las puertas, el fuego, las caídas, los objetos y los supervivientes a mitad de una marcha. Si lo veis, apuntad dónde.
- **En el plano corto de un golpe junto a un muro de fuera,** la cámara puede salir un instante al otro lado. En la escalera ya no: ahí corta.
- **Los iconos de la hoja son los de antes:** las flechas «»»» van ahora con la defensa.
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
| `Bastion-0.14.22-mac.zip` | Mac con Apple Silicon o con Intel: es la misma app para los dos |

## Avisos

- **Solo para Mac:** mientras juguéis en dos Mac, no sale versión para Windows.
- **Los dos jugadores, con la 0.14.22:** con la 0.14.21 no se puede jugar juntos.
- **En el Mac,** la app se llama «Bastion 0.14.22» y no sustituye a la 0.14.21. Borrad las versiones viejas, como «Bastion 0.14.21»: con varias, el Mac puede dejar a la nueva sin red local. Las partidas y los ajustes son los mismos. Si teníais la vieja en el Dock, poned la nueva.
- **En el iPhone y el iPad,** la app se instala desde Xcode. No hay versión para Linux ni para el navegador.
- **Firma:** *ad hoc*. La primera vez que se abre cada versión, Ajustes del Sistema → Privacidad y seguridad → «Abrir igualmente».
- **En el Mac, para jugar a dos:** en Ajustes del Sistema → Privacidad y seguridad → Red local, activad «Bastion 0.14.22». Si salen otras, borradlas.
- **Cortafuegos del Mac:** con cada versión, el Mac vuelve a preguntar si la app puede aceptar conexiones entrantes y si puede buscar en la red local: «Permitir» en los dos.
- **Para jugar,** mejor enchufado y sin modo de bajo consumo.
