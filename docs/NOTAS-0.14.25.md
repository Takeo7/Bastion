# Notas de la 0.14.25

Texto de Lore para la 0.14.25 (30/11), corto: versión pequeña. Sin commit.

**Qué lleva:**
- las esquinas redondeadas del iPhone Duo;
- la salud que sube con su punto (cuadro 228: A);
- los textos con teclas que salían con el dedo.

**Fuentes:**
- `producto/ENTREGA-0.14.25-esquinas-ui.md` y `-esquinas-red.md`;
- `gameplay/MENSAJE-DE-PRODUCTO-0.14.25-salud.md` (lo elegido en el cuadro 228);
- `producto/ENTREGA-0.14.25-ordenador-lore.md`.

**Para Producto, antes de publicar:**
- **La salud, con lo que pide el cuadro y no con la entrega:** Gameplay aún no ha entregado. Lo escrito sigue la orden: el punto y la casilla con salud suben también la actual, y las partidas guardadas no cambian. Si su parte dice otra cosa, cambio las dos líneas.
- **Sin ver:** el tablero de habilidades sin las casillas que asomaban por debajo (UI, `Soldiers.uss`, posterior a la pasada de Red).
- **Corregido de las notas de la 0.14.24:** decían que en el móvil Ajustes ponía «Se guardan en este ordenador.». En el iPhone ya decía «este iPhone»; la foto era del laboratorio en el Mac. Aquí va una línea que lo aclara.

---

**Título:** Bastion 0.14.25: la salud sube con su máximo y nada cae en las esquinas del Duo

Versión 0.14.25 (commit [commit]). Al subir la salud de un soldado con un punto o con una casilla del tablero, sube también la que tiene: de 5 de 5 pasa a 6 de 6. En el iPhone Duo abierto, la interfaz se aparta de las esquinas redondeadas de la pantalla. En el Mac, la interfaz no cambia.

## Partidas guardadas

- **La partida de la 0.14.24 sigue en la 0.14.25.**
- **Quien quedó a «5 de 6» en la 0.14.24** por un punto en Salud sigue así: lo que le falta se cura como una herida.

## Novedades de la 0.14.25

### La salud

- **Al subir la salud máxima, sube también la que tiene el soldado,** y el daño se conserva: de 5 de 5 pasa a 6 de 6, y de 3 de 5, a 4 de 6. Vale para los puntos de característica y para las casillas del tablero que dan salud.

### En el iPhone Duo

- **La interfaz se aparta de las esquinas redondeadas:** 23 puntos por los lados y 10 por arriba. Antes, una esquina del panel «ESCUADRA» del mapa y otra del recuadro del objetivo en combate quedaban dentro de la curva y no se veían. Ningún texto ni botón quedaba cortado.
- **El fondo y el 3D siguen hasta el borde:** solo se aparta la interfaz.
- **Para que todo quepa:**
  - en la Base, las dos placas ya no se pisan;
  - en el Taller, «Cóctel molotov» se lee entero;
  - en la sala, «MULTIJUGADOR» ya no toca la primera tarjeta.
- **Con el tablero de habilidades abierto,** ya no asoman por debajo las casillas de la mochila.
- **En el iPad no cambia nada:** sus esquinas no llegan a la interfaz.

### Textos

- **Ajustes › Controles** dice «Solo para consultar: no se pueden cambiar.». Antes hablaba de teclas también en el móvil, donde la lista es de gestos.
- **En las reglas de moverse,** el salto pide «elegir la casilla otra vez», no «hacer clic otra vez».
- **En el móvil, Ajustes ya decía «Se guardan en este iPhone.»** (o «iPad»). Lo de «este ordenador» que ponían las notas de la 0.14.24 era de una prueba en el Mac.

## Pendiente

- **Sin ver con el dedo:** está visto en el simulador del Duo abierto, midiendo cada botón y cada texto contra la curva de la pantalla, no en un teléfono. Sin abrir allí: la mochila en combate, Ajustes, la sala, Multijugador y las pantallas de fin.
- **Sin ver en un iPad** ni en un iPhone normal. Con el Duo cerrado sale el aviso de abrir el teléfono.

## Lo que sigue sin arreglar

- **La tarjeta de una parada tapa la parada de al lado** mientras está abierta.
- **En el móvil, «Partidas guardadas» tapa medio rótulo de la portada.**
- **En el Duo, el dibujo del mapa acaba en recto** a un poco de los bordes, y la franja de fuera es lisa.
- **Entre vuestros dos Mac solo se entra en un sentido:** cuando aloja Arturo, a Ana le sale la partida, pero no entra. Lo demás pendiente sigue como en las notas de la 0.14.23.

## Descargas

| Archivo | Para |
|---|---|
| `Bastion-0.14.25-mac.zip` | Mac con Apple Silicon o con Intel: es la misma app para los dos |

## Avisos

- **Los dos jugadores, con la 0.14.25.**
- **En el Mac,** la app se llama «Bastion 0.14.25» y no sustituye a la 0.14.24. Borrad las versiones viejas: con varias, el Mac puede dejar a la nueva sin red local. En Ajustes del Sistema → Privacidad y seguridad → Red local, activad «Bastion 0.14.25».
