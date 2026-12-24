# 14 · Cámaras

Escena `CM_Cameras` · código en `Project/Assets/14_Cameras`. Un mercado nocturno visto por un sistema de cámaras completo, escrito desde cero, que enseña lo que está pensando. El lugar, los robots, la luz y los sonidos se generan desde código.

## Idea

Una cámara virtual no dibuja nada: propone un sitio, una mirada y una lente (`Shot`). Todas trabajan a la vez, estén o no en pantalla. Un director elige cuál se ve y cómo se pasa de una a otra. El núcleo (`Scripts/Core`) no usa la escena, así que los tests lo ejecutan directamente.

| Archivo | Qué hace |
|---|---|
| `Stage.cs` | Cajas y postes, barridos de esfera propios, dónde pide cada cámara, y el mercado |
| `Shot.cs` | La propuesta de una cámara, proyectar, apuntar un punto a un sitio de la imagen, encuadrar un grupo |
| `Damp.cs` | Amortiguación que no depende de la frecuencia y sacudida por trauma |
| `Rigs.cs` | Las cámaras virtuales |
| `Director.cs` | Prioridades, fundidos, cortes, colisión de los fundidos, lente |
| `Cinema.cs` | La escena hablada que se rueda sola |
| `Session.cs` | El mensajero, los demás y el recorrido del piloto automático |

La mirada se guarda como guiñada y cabeceo, no como un giro libre: así el horizonte no puede torcerse (solo la sacudida añade alabeo).

## Cámaras

| Tecla | Cámara | Dónde la pide el nivel |
|---|---|---|
| 1 | Tercera persona, sobre el hombro | en todas partes, si nadie más |
| 2 | Seguimiento con zona muerta, zona suave y anticipación | la calle de puestos |
| 3 | Grupo | junto al puesto de comida |
| 4 | Fijada en el rival | la plaza del rival, con *dolly zoom* la primera vez |
| 5 | Grúa sobre una curva Catmull-Rom | la escalera |
| 6 | Planos fijos, que cortan según quién ve mejor | la sala de té |
| 7 | Primera persona | el pasadizo cubierto |
| 8 | Cenital | la azotea |
| 9 | Lateral con zona muerta y bordes de la sala | la galería |

`0` devuelve la elección al director, `C` rueda la escena, `V` cambia a una cámara simple (un desplazamiento fijo, sin nada más) para comparar.

## Colisión y oclusión

La tercera persona lanza una esfera de 20 cm desde el hombro hacia atrás y cuatro sondas en abanico. Una pared a un lado aparta la cámara antes de tocarla; las sondas cercanas al centro la van acercando. Entra con una semivida de 0,06 s y nunca más allá de lo que mide la esfera; sale con 0,45 s. Los postes finos y los objetos pequeños no la empujan: se desvanecen con un tramado si quedan delante.

## Fundidos

Un fundido justo no mezcla posiciones en línea recta. Gira alrededor del mensajero (ángulo, radio y altura) y mueve su sitio en la imagen en línea recta, y de ahí calcula hacia dónde mirar. Si el camino atraviesa una pared, pierde al mensajero o le pasa rozando se prueba por el otro lado, y si tampoco, se corta. Entrar o salir de los planos fijos y de la escena siempre es un corte.

## Encuadre de grupo

Para una guiñada y un cabeceo dados hay una solución exacta: cada lado de la imagen lo decide el punto que más se sale por él. Si una pared no deja alejarse lo necesario, se abre la lente lo justo (por bisección).

## Cine

Para cada frase prueba 56 planos (conjunto, medio, primer plano y por encima del hombro, a ambos lados) y puntúa: visibilidad (tampoco puede quedar otro delante), ojos en un tercio, aire sobre la cabeza y delante de la mirada, no repetir plano y lo que pide la frase. Un plano al otro lado de la línea entre los dos queda descartado. La línea solo se cruza moviéndose: en una frase la cámara da la vuelta en 2,4 s. El panel enseña los cinco mejores y el mapa sus pirámides.

## Lo que se ve al depurar (`B`)

Un mapa sin techos con todas las cámaras como pirámides (la activa en amarillo), las sondas y sus choques, las zonas y la curva de la grúa; las zonas muerta y suave sobre la imagen; las barras de fundido; y dos gráficas, velocidad y giro de la cámara. El mapa se redibuja un fotograma de cada cuatro. En el panel se puede quitar cada idea por separado: amortiguación, anticipación, sondas, vuelta lenta y fundidos justos.

## Medidas

Tests en modo edición, a 60 pasos por segundo salvo donde se dice.

| Medida | Valor |
|---|---|
| Vuelta del piloto automático | 57,7 s, 13 cortes, pasa por todas las cámaras |
| Mensajero a menos del 70 % del centro y a la vista (sin primera persona ni cine) | 100 %; con la cámara simple, 53 % |
| Fotogramas con la cámara dentro de una pared | 0, también con 4 minutos de órdenes al azar |
| Mayor salto entre fotogramas sin corte | 28 cm |
| Mayor giro y mayor aceleración de giro sin corte | 163 °/s y 1122 °/s² |
| Diferencia de recorrido a 30, 60 y 144 pasos por segundo | seguimiento, lateral y cenital: 1 mm; tercera persona: 11 cm |
| Grupos al azar (2000) | nadie pasa del 86 % de la imagen |
| Pares de planos al azar (500) con el mensajero siempre dentro | 500 con fundido justo, 304 con uno simple |
| Mínima distancia a la cabeza del mensajero (sin primera persona ni cine) | 1,09 m |
| Sacudida máxima | 8,6 cm, desaparece del todo a los 0,92 s |
| Basura por paso | ninguna en el núcleo |
| Fotogramas por segundo a 1280×720, Intel UHD integrada | 91–104 con la depuración, 95–112 sin ella |
| Fotogramas por segundo a 1280×720, GTX 1660 Ti, con la depuración | 100–185 |
| Dibujos y triángulos por fotograma | 100–350 y 0,11–0,35 millones |
| Construir y alumbrar el mercado | 1,3–1,8 s (113 141 triángulos) |

Las cifras de fotogramas son medias de tramos de 5 s en el equipo libre. Con otros programas pesados abiertos, la integrada llegó a caer por debajo de 20, con parones de 0,4 s.

## Límites

- El escenario son cajas alineadas con los ejes y postes: los barridos son propios y no sirven para mallas cualesquiera.
- La tercera persona no da el mismo recorrido a todas las frecuencias (hasta 11 cm de diferencia), por las sondas.
- El cine solo entiende dos que hablan y un guion fijo. Por encima del hombro, el de delante puede llenar un tercio de la imagen.
- Al fijar al rival, el mensajero puede tapar parte de su cuerpo.
- El paso de los robots es sencillo y al correr se ve rígido.
- Sin probar: la versión web, jugarlo a mano (se ha comprobado con el piloto automático y capturas) y escuchar los sonidos.

## Para hacer imágenes

`-camAt 25` adelanta el piloto automático 25 s; `-camView 1..9` fija una cámara, `-camCine` rueda la escena, `-camSimple`, `-camNoDebug` y `-camStill` hacen lo que dicen; `-camStats` escribe las medidas en el registro cada 5 s; `-camThumb ARCHIVO` guarda la miniatura del menú.
