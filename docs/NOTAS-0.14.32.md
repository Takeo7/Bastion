# Notas de la 0.14.32

Texto de Producto para la 0.14.32 (7/12). Sin commit.

**Qué lleva:** el mapa de expedición de las notas de Arturo del 7/12 (`producto/notas-2026-12-07/PLAN.md`, apartados A y B): el icono de cada sitio, los caminos y las tres tarjetas.

**Fuentes:** `ui/ENTREGA-0.14.32-mapa-ui.md`, `ui/ENTREGA-0.14.32-tarjetas-ui.md`, `gameplay/ENTREGA-0.14.32-campo-con-casas.md` y el tablero de Producto (7/12).

---

**Título:** Bastion 0.14.32: el mapa de expedición con el icono de cada sitio y tres tarjetas

Versión 0.14.32 (commit [commit]). El mapa de expedición enseña en cada parada el sitio donde se juega, el camino hecho en blanco y tres tarjetas, con la de la derecha siempre a la vista.

## Partidas guardadas

- **La partida de la 0.14.31 sigue en la 0.14.32.** No cambia ninguna regla.

## Novedades de la 0.14.32

### El mapa de expedición

- **Cada parada lleva el icono de su sitio:** Ciudad, Pueblo, Polígono, Fábrica, Área de servicio, Campo, Hospital, Oficinas, Comisaría, Centro comercial, Nave y Camping. El jefe, con el de Fábrica en rojo. Refugio, Trueque y las demás paradas sin sitio, con su icono de siempre.
- **Campo con casas o sin ellas:** una veleta si en el mapa queda alguna casa en pie; una flor si solo hay ruinas (más o menos 1 de cada 11 campos).
- **El camino hecho va en blanco,** y las paradas recorridas, con la cara en blanco, también el refugio y la base. Los caminos pendientes, en gris, más gruesos que las curvas del fondo.
- **Todas las paradas, del mismo tamaño.**
- **Lo que aún no se ve** lleva una placa gris en vez del punto; al revelarse, el icono de su sitio.
- **La parada donde estáis ya no lleva aro:** el camino blanco acaba en ella.

### Las tarjetas

- **Escuadra, mapa y destinos, en tres tarjetas separadas.**
- **La de la derecha siempre se ve,** con las paradas a las que se puede ir: todas si nadie ha señalado; si alguien señala, solo las señaladas, cada una una vez.
- **Con el cursor encima de una parada,** la derecha enseña su información; al quitarlo, vuelve la lista. Una parada sin revelar dice «Aún no se ve qué hay.».
- **Los cambios entran con un fundido corto.**
- **En pantalla táctil,** el primer toque enseña la parada y el segundo la señala.

## Pendiente

- **Sin ver aún:** el fundido en movimiento, una pasada táctil en el iPhone y el Duo tocando una parada.
- **Las tarjetas son oscuras,** con una línea fina, no blancas como en el dibujo de la maqueta.
- **«Mapas» en el menú, con Ciudad 01,** va en una versión aparte.

## Lo que sigue sin arreglar

- **Entre vuestros dos Mac solo se entra en un sentido:** cuando aloja Arturo, a Ana le sale la partida, pero no entra. Para saber la causa hacen falta los `red.log` de los dos Mac, el que aloja y el de Ana. Están en Finder › Ir › Ir a la carpeta… › `~/Library/Application Support/Bastion-Unity/Bastion/`. Mandadlos, con la hora del intento y si alguno iba por cable.
- **Agachado, la punta del arma que cuelga de la cadera se mete en el suelo.**
- **La bajada del bate queda tapada** por la espalda y la mochila del soldado.
- Lo demás pendiente sigue como en las notas de la 0.14.31.

## Descargas

| Archivo | Para |
|---|---|
| `Bastion-0.14.32-mac.zip` | Mac con Apple Silicon o con Intel: es la misma app para los dos |

## Avisos

- **Mac aquí; iPhone y Mac también por TestFlight.**
- **Los dos jugadores, con la 0.14.32:** con la 0.14.31 no se puede jugar juntos.
- **En el Mac,** la app se llama «Bastion 0.14.32» y no sustituye a la 0.14.31. Borrad las versiones viejas: con varias, el Mac puede dejar a la nueva sin red local. En Ajustes del Sistema → Privacidad y seguridad → Red local, activad «Bastion 0.14.32».
