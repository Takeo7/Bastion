# Notas de la 0.14.29

Texto de Lore para la 0.14.29 (6/12). Sin commit.

**Qué lleva:**
- «Dos manos» con sus animaciones: un golpe de cada mano (cuadro 255);
- La Lata sin sillas ni adornos en su camino (de la pasada de la 0.14.28).

**Fuentes:**
- los partes `producto/ENTREGA-0.14.29-dos-manos-arte.md` y `producto/ENTREGA-0.14.29-gameplay.md`;
- el cuadro 255 en `producto/RUNS.md`;
- `lore/MENSAJE-DE-PRODUCTO-0.14.29-notas-version.md`.

**Para Producto, antes de publicar:**
- **El último apartado de Arte es el de las 15:21,** con los dos candidatos, antes del cuadro 255. Lo de «Dos manos» sale de ahí (columna B) y del cuadro. Si Arte cierra B con algo distinto, hay que mirarlo.
- **Una parada a medias, con su silla:** el parte de Gameplay no lo dice; lo he mirado en el código. Los adornos van en la partida guardada (`GameState.Interiors`), y las sillas se quitan solo al hacer el mapa (`Generate.cs:695`, `Mapgen.ClearWay`). Lo nuevo sale desde la siguiente parada.
- **La hoguera del camping** y dos de sus sillas quedan a una casilla del carril de La Lata. Gameplay lo deja para un cuadro; no va en las notas.
- **«Pendiente» está vacío.**

---

**Título:** Bastion 0.14.29: «Dos manos» con un golpe de cada mano y La Lata sin sillas en su camino

Versión 0.14.29 (commit [commit]). «Dos manos» ya se ve: el arma de la otra mano va en la mano izquierda, y en el Tajo cada mano da su golpe. Además, en el camino por donde sale La Lata ya no quedan sillas ni otros adornos.

## Partidas guardadas

- **La partida de la 0.14.28 sigue en la 0.14.29.**
- **Una parada a medias guarda su mapa,** con lo que tuviera en el camino de La Lata. Lo de las sillas sale desde la siguiente parada.

## Novedades de la 0.14.29

### «Dos manos»

- **El arma de la otra mano se ve en la mano izquierda.** Con el arma larga en las manos, cuelga de la cadera, y pasa a la mano izquierda al sacar la de la derecha.
- **En el Tajo, primero pega la derecha y luego la izquierda,** cada arma con su propio golpe: por ejemplo, el machete da su tajo y luego el bate baja de arriba abajo.
- **Si el primer golpe abate, no hay segundo:** un solo golpe, y el soldado vuelve al arma larga.
- **El bate con otra arma** en la otra mano pega con una mano. Solo, sigue a dos manos.
- **El ritmo del Tajo no cambia:** cada golpe cae a su hora, como antes.

### La Lata sin sillas en su camino

- **Al hacer el mapa se quitan los adornos del suelo** que caen en el sitio de La Lata o en el camino por donde sale: sillas, un saco de dormir, un tendedero. Pasaba en el camping, cuando La Lata sale de frente.
- **No cambia ninguna casilla** ni nada que se pueda registrar: solo se van esos adornos.
- **El campamento de los Saqueadores no cambia:** sus sillas, su valla y sus cajas siguen donde estaban.

## Pendiente

- **Visto con la app, a uno y a dos:**
  - «Dos manos» con machete y bate: el tajo del machete y luego el bate con la izquierda, de arriba abajo. Si el primero abate, un solo golpe;
  - dos machetes, y cuchillo y palo, con sus dos golpes;
  - el Tajo con una sola arma, igual que antes;
  - La Lata, que sale de frente en un camping sin sillas en su camino;
  - a dos, el compañero ve los dos golpes, de lejos.
- **Visto en parte:** el bate solo, desde arriba: no se distingue si va a dos manos. Junto a la hoguera del camping queda una silla muy cerca del lado de La Lata; no se ve que la toque.
- **Sin ver aún en la app:** el arma de la otra mano andando de cerca y agachado; un segundo golpe fallado.
- **Sin ver en ningún sitio:**
  - el primer golpe acierta y el segundo falla;
  - el arma de la otra mano en vigilancia;
  - katana, espada, palanca, sartén, rastrillo y motosierra en cualquiera de las dos manos;
  - el Tajo con dos armas a través de barrotes;
  - el iPhone y el Duo.

## Lo que sigue sin arreglar

- **Entre vuestros dos Mac solo se entra en un sentido:** cuando aloja Arturo, a Ana le sale la partida, pero no entra. Para saber la causa hacen falta los `red.log` de los dos Mac, el que aloja y el de Ana. Están en Finder › Ir › Ir a la carpeta… › `~/Library/Application Support/Bastion-Unity/Bastion/`. Mandadlos, con la hora del intento y si alguno iba por cable.
- **Agachado, la punta del arma que cuelga de la cadera se mete en el suelo.** Ya pasaba con la del cinturón.
- **La bajada del bate queda tapada** por la espalda y la mochila del soldado. Se ve el bate arriba y la estela.
- **En el Duo, la tarjeta de una parada tapa la parada de al lado** mientras está abierta.
- **En el Duo, el dibujo del mapa acaba en recto** a un poco de los bordes.
- Lo demás pendiente sigue como en las notas de la 0.14.23.

## Descargas

| Archivo | Para |
|---|---|
| `Bastion-0.14.29-mac.zip` | Mac con Apple Silicon o con Intel: es la misma app para los dos |

## Avisos

- **Solo para Mac.**
- **Los dos jugadores, con la 0.14.29:** con la 0.14.28 no se puede jugar juntos.
- **En el Mac,** la app se llama «Bastion 0.14.29» y no sustituye a la 0.14.28. Borrad las versiones viejas: con varias, el Mac puede dejar a la nueva sin red local. En Ajustes del Sistema → Privacidad y seguridad → Red local, activad «Bastion 0.14.29».
