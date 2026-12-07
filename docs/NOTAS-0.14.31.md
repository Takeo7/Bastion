# Notas de la 0.14.31

Texto de Producto para la 0.14.31 (7/12). Sin commit.

**Qué lleva:** cada punto de característica sube 1, hasta 100 (cuadro 257); el equipo con sus iconos (cuadro 256); «Aplicar» y el número en «Tablero de habilidades».

**Fuentes:** `gameplay/ENTREGA-0.14.31-lineal-gameplay.md`, `ui/ENTREGA-0.14.31-huecos-ui.md` y el tablero de Producto (7/12).

---

**Título:** Bastion 0.14.31: cada punto de característica sube 1

Versión 0.14.31 (commit [commit]). Cada punto de característica sube 1, hasta 100. El equipo enseña sus iconos y el tablero de habilidades, los puntos que quedan.

## Partidas guardadas

- **La partida de la 0.14.30 sigue en la 0.14.31.**
- **Los soldados que ya tenéis conservan sus cifras:** al cargar, sus puntos gastados se convierten en los que dan lo mismo con la regla nueva. Los puntos sin gastar no cambian.

## Novedades de la 0.14.31

### Características

- **Cada punto sube 1 la característica que elijas,** siempre igual. Antes cada punto daba menos que el anterior.
- **Todas llegan hasta 100,** también Defensa (antes, como mucho 75).
- **Se ganan los mismos puntos:** 2 por parada cumplida y 1 más si no cae nadie.
- **Al darle a «Aplicar»,** desaparece el «N por gastar» si ya no queda ninguno.

### Tablero de habilidades

- **El botón lleva un círculo con los puntos de habilidad que quedan por gastar.** Sustituye al texto que iba al lado.

### Equipo

- **Los huecos vacíos enseñan su icono en gris apagado:** fusil, pistola, cuerpo a cuerpo, chaleco (un escudo) y los dos del cinturón (una granada).
- **Las armas equipadas salen con su dibujo a color,** como en la mochila, en el mapa y en el Alijo.

## Pendiente

- **Sin ver aún en la app:** una partida de la 0.14.30 cargada con soldados que ya tenían puntos gastados. La conversión está probada en el motor, no en una partida real.
- **Defensa al 100 %** no se ha jugado: con eso no te aciertan.
- El botón «▲ N puntos por gastar» de las tarjetas de la escuadra sigue con texto.

## Lo que sigue sin arreglar

- **Entre vuestros dos Mac solo se entra en un sentido:** cuando aloja Arturo, a Ana le sale la partida, pero no entra. Para saber la causa hacen falta los `red.log` de los dos Mac, el que aloja y el de Ana. Están en Finder › Ir › Ir a la carpeta… › `~/Library/Application Support/Bastion-Unity/Bastion/`. Mandadlos, con la hora del intento y si alguno iba por cable.
- **Agachado, la punta del arma que cuelga de la cadera se mete en el suelo.**
- **La bajada del bate queda tapada** por la espalda y la mochila del soldado.
- **En el Duo, la tarjeta de una parada tapa la parada de al lado** mientras está abierta.
- **En el Duo, el dibujo del mapa acaba en recto** a un poco de los bordes.
- Lo demás pendiente sigue como en las notas de la 0.14.29.

## Descargas

| Archivo | Para |
|---|---|
| `Bastion-0.14.31-mac.zip` | Mac con Apple Silicon o con Intel: es la misma app para los dos |

## Avisos

- **Mac aquí; iPhone y Mac también por TestFlight.**
- **Los dos jugadores, con la 0.14.31:** con la 0.14.30 no se puede jugar juntos.
- **En el Mac,** la app se llama «Bastion 0.14.31» y no sustituye a la 0.14.30. Borrad las versiones viejas: con varias, el Mac puede dejar a la nueva sin red local. En Ajustes del Sistema → Privacidad y seguridad → Red local, activad «Bastion 0.14.31».
