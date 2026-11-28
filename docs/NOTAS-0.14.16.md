# Notas de la 0.14.16

Texto de Lore para la 0.14.16. Lo pidió Producto el 28/11 (`lore/MENSAJE-DE-PRODUCTO-0.14.16.md`). Corto. Sin commit.

**Qué lleva:**
- las reglas de las notas de Ana y Arturo del 28/11 (cuadros 188 a 195): el daño del salto, las tiendas del camping, las puertas, los muertos de arriba, la escalera y el callejón;
- los peldaños «solo a lo largo» y el velo de la portada (cuadro 196);
- el aspecto de las tiendas, de la puerta rota y del callejón, y el nombre «tienda familiar» (cuadro 197).

**Lo que no lleva:** controlar al zombi en que se convierte el último soldado (nota 3). Va aparte, después; está en «Pendiente».

**Fuentes:**
- `producto/ENTREGA-0.14.16-gameplay.md`, `-ui.md`, `-arte.md` y `-lore.md`;
- `gameplay/notas-28-11/CONTRATO-0.14.16.md`;
- `producto/RUNS.md` (cuadros 195 a 197) y `TABLERO.md`;
- las notas de la 0.14.15.

**Lo de Lore, en el árbol y sin commit:** los textos del salto, la escalera, las puertas y las tiendas, y las «Notas de la doctora» del diario.

**Sin probar, para Producto:**
- **Nada se ha visto en la app** ni a dos: solo en el editor y en el laboratorio. Tampoco el dedo, el iPhone y el iPad, ni Windows.
- **El banco de bots** (`bots/PARA-PRODUCTO-0.14.16-banco.md`) es de antes del cuadro 196, y el bot casi no sube a las plantas altas: arriba, sin medir.
- **UI no ha visto:**
  - el aviso «y muere» ni un salto de dos plantas;
  - la tienda familiar, la de cuarentena ni una ya registrada bajo el puntero;
  - al muerto rompiendo la puerta a la vista, ni a otro pasando detrás;
  - un peldaño elegido desde la planta de arriba.
- **Arte no ha visto:**
  - la tienda militar y la de cuarentena cerradas dentro del juego;
  - el callejón de las oficinas y la comisaría, ni de noche.
- **El velo nuevo** es una cuenta de UI sobre la app, sin ver en la app.

Es para Arturo y Ana: cuenta qué cambia al jugar. Va para Mac y Windows; lo del iPhone y el iPad, para la app que Arturo instala desde Xcode. Producto completa al publicar lo que va entre [corchetes]: el commit. Desde «Título» hasta el final es el texto de la release, con el formato de [NOTAS-UNITY.md](NOTAS-UNITY.md).

---

**Título:** Bastion 0.14.16: puertas, escaleras, saltos y tiendas

Versión 0.14.16 (commit [commit]). Las reglas de vuestras notas del 28/11: el salto hace más daño, las tiendas del camping se registran, los muertos rompen las puertas cerradas y pierden el turno, y en la escalera uno se para en cada peldaño. Además, en el hospital, las oficinas y la comisaría hay un callejón al que saltar, y cuántos muertos hay arriba se sortea. Y la portada, más oscura.

## Partidas guardadas

- **La partida de la 0.14.15 sigue en la 0.14.16.**
- **Una etapa ya empezada se queda con su mapa:**
  - sin callejón;
  - con las tiendas sin registro;
  - con los muertos de arriba donde estaban.

  El salto, las puertas y la escalera nuevos valen ya en ella. La etapa siguiente sale con todo.
- **Si la 0.12.26 o la 0.12.27 apartó vuestra expedición,** la 0.14.16 también la recupera sola (notas de la 0.14.14).

## Novedades de la 0.14.16

### El salto

- **Saltar quita 1 o 2 de salud desde la planta 1, y 2 o 3 desde la planta 2.** Se sortea al caer, y el blindaje no protege. Hasta ahora era 1 por planta. Vale igual para los muertos y para quien cae con el suelo que hunde una granada.
- **El aviso, al señalar la casilla,** dice cuánto: «Salto de una planta: −1 o −2 de salud». Si puede matar, sale en rojo y termina en «y puede morir»; si mata seguro, en «y muere».

### Las tiendas del camping

- **Se registran,** cada una una vez, desde cualquier casilla a su lado.
- **La de campaña y la familiar** (la alargada): suministros, un botiquín o nada. Una de cada tres está vacía desde el principio.
- **Las dos militares** del recinto vallado (una es la de cuarentena): siempre algo. Un arma larga con un cargador, un chaleco o una medicina.
- **La que guarda algo se ve cerrada;** la registrada o vacía, abierta.
- **Las tiendas del campamento de los saqueadores** no se registran: su botín sigue en las cajas del alijo.
- **En las caravanas** se sigue entrando, como en una casa.

### Las puertas

- **Un muerto que va a por alguien, o hacia un ruido, y llega a una puerta cerrada, se para y la rompe.**
  - Pierde el resto del turno.
  - El golpe se oye como una ventana rota.
  - Los que vienen detrás pasan.

  Hasta ahora la abrían al pasar, sin pararse. Cerrar una puerta detrás de vosotros frena al primero un turno.
- **La puerta queda rota:** la hoja, en el suelo, y ya no se cierra. Junto a una rota, «Cerrar la puerta» sale apagada y dice por qué.
- **Los muertos que no van a por nadie** no cruzan puertas cerradas.
- **En el registro:** «Un Zombi rompe la puerta y se le acaba el turno.». Si se ve la puerta y no al muerto, «Rompen la puerta desde el otro lado.».
- **Sin cambios:**
  - los soldados y los enemigos vivos abren y cierran como siempre;
  - las puertas con llave no las rompe nadie.
- **Las «Notas de la doctora» del diario** ya no dicen que una puerta no los frena.

### Los muertos de arriba

- **En el hospital, las oficinas y la comisaría,** cuántos muertos hay en las plantas de arriba se sortea al empezar: entre una sexta parte y dos terceras partes de los del mapa. El total no cambia.
- De media, arriba hay menos que antes (en el hospital en Difícil, unos 6 en vez de 10), y unas etapas tienen muchos más que otras.

### La escalera

- **Cada peldaño es una casilla:** se puede acabar la marcha en él, esperar y disparar desde él, sin cobertura. Los muertos también se paran en ella. Hasta ahora nadie se paraba: un muerto al pie o en el rellano la cerraba entera, y no se podía bajar a pegarle.
- **A quien está en un peldaño** solo se le golpea, se le muerde, se le cura o se le pasa algo a lo largo de la escalera: desde el peldaño de al lado, el pie o el rellano. Nunca por encima de la barandilla.
- **Sin cambios:**
  - se entra solo por el pie o por el rellano;
  - quien está en un peldaño la cierra: nadie pasa por su lado.
- **Si se corta la marcha en la escalera,** el soldado se queda en su peldaño.
- **Para pararse en un peldaño,** se señala en la escalera: el alcance se dibuja sobre los peldaños.
- **Si alguien cierra la escalera,** la nota bajo el puntero dice quién: «Escalera cerrada: un Zombi está en un peldaño.».
- **El plano corto de un golpe en la escalera** corta en vez de viajar si cruzaría un muro, y enseña a quien golpea y a su blanco.

### El callejón del hospital, las oficinas y la comisaría

- **Alrededor del edificio hay un callejón,** unido a la calle por las dos esquinas y cerrado por una verja. En el hospital y las oficinas va por los lados y por detrás; en la comisaría, solo por los lados, porque detrás sigue el patio.
- **Se salta a él desde casi todas las ventanas de arriba.** En el hospital, antes solo dejaban saltar 16 de cada 100; ahora, 94.
- **La planta baja no da al callejón:** al callejón se llega saltando o andando desde la calle. La Lata sigue en la calle: quien salta da la vuelta hasta ella.
- **Al empezar no hay muertos en el callejón,** y los refuerzos no llegan por él. Los que os persiguen saltan detrás, bajan por la escalera o rodean el edificio.

### La portada

- **El velo, más oscuro y menos azul,** como la maqueta. En la app salía más claro que en ella.

## Pendiente

- **Controlar al zombi en que se convierte vuestro último soldado** va aparte, después.
- **La dificultad,** medida con bots en 1000 combates: caen algo menos soldados que en la 0.14.15, sobre todo en el hospital y la comisaría, y el camping da la mitad más de suministros. Los bots casi no suben a las plantas altas: cómo se nota arriba está sin medir. Apuntad lo que notéis.
- **Sin ver aún en la app:** todo lo de arriba, también a dos por red; el dedo; el iPhone y el iPad; Windows.

## Lo que sigue sin arreglar

- **Entre vuestros dos ordenadores, la conexión aún no llega,** y no se sabe por qué. Si os pasa, apuntad qué dice el aviso y guardad el `red.log` de los dos, en la carpeta de datos.
- **Unirse no se ha probado entre dos ordenadores:** las pruebas se han hecho con las dos apps en el mismo ordenador.
- **Si quien empezó la partida tiene dos soldados y los dos están en la escuadra,** al entrar el otro con la expedición en marcha se le sigue prestando uno, como antes.
- **Puede quedar alguna parada sin motivo al andar:** se ha quitado la del grupo que no se ve, pero no se han medido las de las puertas, el fuego, las caídas, los objetos y los supervivientes a mitad de una marcha. Si lo veis, apuntad dónde.
- **En el plano corto de un golpe junto a un muro de fuera,** la cámara puede salir un instante al otro lado. En la escalera ya no: ahí corta.
- **El icono de la esquiva** en la hoja (las flechas «»»») no se entiende sin su ayuda.
- **Algunas ayudas de la hoja** solo dicen el nombre (la salud, la voluntad, el daño…) y no qué es.
- **Al abrir «Unirse por dirección» con el teclado,** hay que pinchar el campo para escribir.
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
- **Windows:** construida desde el Mac; aún no se ha probado en un PC.

## Descargas

| Archivo | Para |
|---|---|
| `Bastion-0.14.16-mac.zip` | Mac con Apple Silicon o con Intel: es la misma app para los dos |
| `Bastion-0.14.16-win-x64.zip` | Windows: descomprimir y abrir `Bastion.exe` |

## Avisos

- **Los dos jugadores, con la 0.14.16:** con la 0.14.15 no se puede jugar juntos.
- **En el Mac,** la app se llama «Bastion 0.14.16» y no sustituye a la 0.14.15. Borrad las versiones viejas, como «Bastion 0.14.15»: con varias, el Mac puede dejar a la nueva sin red local. Las partidas y los ajustes son los mismos. Si teníais la vieja en el Dock, poned la nueva.
- **En Windows,** la carpeta se llama «Bastion 0.14.16».
- **Descargas solo para Mac y Windows:** no hay versión para Linux ni para el navegador. En el iPhone y el iPad, la app se instala desde Xcode.
- **Firma:**
  - Mac: firma *ad hoc*. La primera vez que se abre cada versión, Ajustes del Sistema → Privacidad y seguridad → «Abrir igualmente».
  - Windows: sin firmar. «Más información» → «Ejecutar de todas formas».
- **En el Mac, para unirse:** en Ajustes del Sistema → Privacidad y seguridad → Red local, activad «Bastion 0.14.16». Si salen otras, borradlas.
- **Cortafuegos del Mac:** con cada versión, el Mac vuelve a preguntar si la app puede aceptar conexiones entrantes y si puede buscar en la red local: «Permitir» en los dos.
- **Por internet:** con algunas compañías, aunque salga la dirección de internet, desde fuera no se llega, y quien se une ve «No responde nadie…». Entonces, Tailscale.
- **Para jugar,** mejor enchufado y sin modo de bajo consumo.
