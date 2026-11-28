# Notas de la 0.14.17

Texto de Lore para la 0.14.17. Lo pidió Producto el 28/11. Corto. Sin commit.

**Qué lleva:** «todo en local» (Arturo, 28/11: «quita todo lo de tailscale, abrir puertos del router ni direcciones. Todo en local.»):
- se juega a dos solo en la misma red, con la tarjeta;
- fuera la dirección, la clave, el router y Tailscale;
- la búsqueda en la red (cuadro 199), también en el iPhone y el iPad;
- los avisos nuevos, cuando la app sabe por qué no se entra;
- cada intento, escrito en `red.log`.

**Fuentes:**
- `producto/CONTRATO-0.14.17-local.md`;
- `producto/ENTREGA-0.14.17-red.md`, `-ui.md` y `-lore.md`;
- `lore/MENSAJE-DE-RED-0.14.17.md`;
- `producto/RUNS.md` (cuadros 198 y 199);
- las notas de la 0.14.16.

**Lo de Lore, en el árbol y sin commit:** las frases nuevas de `Lore.JoinText` y fuera las de dirección.

**Sin probar, para Producto:**
- **Nada se ha visto en la app** ni en una red de verdad: los avisos, UI los ha puesto a mano en el laboratorio. La búsqueda, Red la ha medido con conexiones simuladas y por TCP en un solo equipo; lo que tarda en una casa lo dirá `red.log`.
- **Supuestos de Red sin probar:** que sin «Red local» la baliza y la conexión fallen con «sin ruta»; el texto de `socketfilterfw` con una app bloqueada; una VPN que no toca las rutas solo se ve al no entrar.
- **Tampoco** el iPhone y el iPad (ni si allí se leen las redes), ni Windows, cuyo cortafuegos no se detecta.

Es para Arturo y Ana: cuenta qué cambia al jugar. Va para Mac y Windows; lo del iPhone y el iPad, para la app que Arturo instala desde Xcode. Producto completa al publicar lo que va entre [corchetes]: el commit. Desde «Título» hasta el final es el texto de la release, con el formato de [NOTAS-UNITY.md](NOTAS-UNITY.md).

---

**Título:** Bastion 0.14.17: solo en la misma red

Versión 0.14.17 (commit [commit]). A dos se juega solo en la misma red de casa: la partida del otro sale sola en «Multijugador». Fuera la dirección, la clave, el router y Tailscale. Si la partida no sale o no deja entrar, el juego dice por qué cuando lo sabe, y cada intento queda escrito en `red.log`.

## Partidas guardadas

- **La partida de la 0.14.16 sigue en la 0.14.17,** con los mismos asientos.
- **Si la 0.12.26 o la 0.12.27 apartó vuestra expedición,** la 0.14.17 también la recupera sola (notas de la 0.14.14).

## Novedades de la 0.14.17

### Solo en la misma red

- **Los dos, en la misma red de casa,** por wifi o por cable, pero no en la wifi de invitados.
- **Quien aloja pulsa «Alojar».** Al otro le sale «Unirse a Ana» en «Multijugador», y entra con ella.
- **La sala y el menú (Esc)** dicen solo eso: «Quien juegue contigo en tu misma red verá «Unirse a Ana» en «Multijugador».»
- **La sala solo deja entrar desde la red de casa.** Desde fuera no entra nadie, tampoco por Tailscale ni por un puerto que una versión vieja dejara abierto en el router.

### Lo que se quita

- **«Unirse por dirección»,** con la dirección y la clave.
- **Las direcciones de la sala y del menú,** con «Copiar» y «Otras direcciones».
- **«Abrir el puerto del router»,** en Ajustes.
- **Jugar por internet y Tailscale.**

### La búsqueda en la red

- **Mientras no sale nada,** «Multijugador» dice «Buscando partidas en tu red…».
- **Si en 4 segundos no se oye ninguna partida,** el juego pregunta a cada aparato de vuestra red (hasta 253 direcciones) si tiene una abierta. Cada partida sale en cuanto contesta. Mientras no salga ninguna, vuelve a preguntar cada 15 segundos.
- **En el iPhone y el iPad se busca así desde el principio,** porque allí no se oyen las partidas: ya se unen sin escribir nada.
- **Una partida de otra versión ya no se esconde:** «Ana tiene abierta una partida de la 0.14.16, y tú tienes la 0.14.17. Poned los dos la misma versión.»

### Los avisos nuevos

En «Multijugador», al pulsar la tarjeta y en la sala, el juego dice qué pasa cuando lo sabe:
- **sin red:** «Este ordenador no está conectado a ninguna red…»;
- **el permiso de «Red local» del Mac,** también al alojar: dónde activarlo;
- **una VPN o Tailscale encendida:** «…Apágala para jugar a dos.»;
- **el cortafuegos del Mac,** al alojar: dónde dejar entrar a Bastion;
- **la partida ya no está abierta:** que vuelva a pulsar «Alojar»;
- **la partida sale pero no deja entrar:** que quien aloja mire su VPN y su cortafuegos;
- **nada a los 8 segundos:** «¿No sale la partida? Los dos tenéis que estar en la misma red de casa (no en la wifi de invitados), con la misma versión y sin VPN.»

### `red.log`

- **Cada intento de unirse queda escrito:** a quién, cómo se encontró la partida, las redes de cada ordenador, cuánto tardó y, si no entra, por qué.
- **Quien aloja apunta** sus redes al abrir la sala, cada conexión que llega y las que rechaza por no ser de la red de casa.
- **Las apps de nuestras pruebas** ya no escriben en vuestro `red.log`.

## Pendiente

- **Sin ver aún en la app:** la búsqueda en una red de verdad, los avisos, el iPhone y el iPad, Windows.

## Lo que sigue sin arreglar

- **Entre vuestros dos Mac, la conexión aún no llega, y la causa sigue sin conocerse:** sin VPN, sin Tailscale y sin cortafuegos falla igual. Esta versión deja escrito en `red.log` cada intento de unirse, con su motivo y la red de cada uno. Si os pasa, mandad el `red.log` de los dos (en el Mac, `~/Library/Application Support/Bastion-Unity/Bastion/`).
- **Lo que más sospechamos:** el código de unirse es el mismo desde la 0.12, pero desde la 0.14.8 cada versión se queda en Aplicaciones junto a las anteriores, y con varias copias el Mac puede dejar a la nueva sin «Red local». Antes de probar, en los dos Mac: borrad todos los Bastion menos el 0.14.17, mirad que esté activado en Ajustes del Sistema › Privacidad y seguridad › Red local, y probad los dos por wifi.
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
- **Windows:** construida desde el Mac; aún no se ha probado en un PC.

## Descargas

| Archivo | Para |
|---|---|
| `Bastion-0.14.17-mac.zip` | Mac con Apple Silicon o con Intel: es la misma app para los dos |
| `Bastion-0.14.17-win-x64.zip` | Windows: descomprimir y abrir `Bastion.exe` |

## Avisos

- **Los dos jugadores, con la 0.14.17:** con la 0.14.16 no se puede jugar juntos.
- **En el Mac,** la app se llama «Bastion 0.14.17» y no sustituye a la 0.14.16. Borrad las versiones viejas, como «Bastion 0.14.16»: con varias, el Mac puede dejar a la nueva sin red local. Las partidas y los ajustes son los mismos. Si teníais la vieja en el Dock, poned la nueva.
- **En Windows,** la carpeta se llama «Bastion 0.14.17».
- **Descargas solo para Mac y Windows:** no hay versión para Linux ni para el navegador. En el iPhone y el iPad, la app se instala desde Xcode.
- **Firma:**
  - Mac: firma *ad hoc*. La primera vez que se abre cada versión, Ajustes del Sistema → Privacidad y seguridad → «Abrir igualmente».
  - Windows: sin firmar. «Más información» → «Ejecutar de todas formas».
- **En el Mac, para jugar a dos:** en Ajustes del Sistema → Privacidad y seguridad → Red local, activad «Bastion 0.14.17». Si salen otras, borradlas.
- **Cortafuegos del Mac:** con cada versión, el Mac vuelve a preguntar si la app puede aceptar conexiones entrantes y si puede buscar en la red local: «Permitir» en los dos.
- **Para jugar,** mejor enchufado y sin modo de bajo consumo.
