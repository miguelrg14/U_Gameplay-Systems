# 13 · Parkour

Escena `PK_Parkour` · código en `Project/Assets/13_Parkour`. Un mensajero trepa un monasterio en ruinas sobre el mar para tocar su última campana. El nivel, el personaje, las animaciones y los sonidos se generan desde código.

## Idea

Ningún borde está marcado a mano. El nivel son cajas; de ellas se sacan los agarres, con los agarres se construye un grafo de movimientos y cada salto se resuelve para caer exactamente en uno.

| Paso | Archivo | Qué hace |
|---|---|---|
| Piedra | `Stone.cs`, `Place.cs` | Cajas, rayos y colisiones propias; el monasterio y sus 14 puntos de control |
| Agarres | `Ledges.cs` | Recorre las aristas altas de cada caja y prueba cada 10 cm si caben las manos |
| Grafo | `Graph.cs` | Sitios donde estar de pie o colgado y los movimientos entre ellos |
| Vuelos | `Arc.cs` | La parábola más baja que llega sin atravesar piedra |
| Cuerpo | `Climber.cs`, `Poser.cs` | Máquina de estados y poses calculadas por dónde van manos y pies |

## Agarres

Una arista sirve si nada la tapa por encima ni por delante, y si debajo cabe un cuerpo colgado o el suelo está lo bastante cerca para alcanzarla. De cada punto se anota además si se puede subir encima y si los pies encuentran pared. Los tramos seguidos de cajas distintas se unen en un solo borde, salvo los que se derrumban.

## Grafo y vuelos

Los movimientos son andar, saltar, agarrarse, desplazarse por el borde, doblar una esquina, saltar hacia arriba, a un lado o hacia atrás, soltarse, trepar, deslizarse y la cuerda. Cada vuelo se comprueba contra la piedra antes de entrar en el grafo, con un máximo de velocidad horizontal y vertical según desde dónde se salta. En vuelo el destino se vuelve a apuntar hasta 0,1 s antes de llegar.

El mismo grafo sirve al piloto automático (`P`), que solo pulsa lo que pulsaría una persona, y a la marca que aparece al colgar o al borde de un salto: es el punto exacto al que lleva `Espacio`. Las pulsaciones algo tempranas o tardías se perdonan (0,18 s antes del aterrizaje, 0,12 s después del borde).

## Cuerda (`Rope.cs`)

Una masa en una longitud rígida, que se puede bombear, y una cadena dibujada que la sigue. Al agarrarla solo sobrevive la velocidad en la dirección del balanceo.

## Personaje y poses (`Poser.cs`, `Hero.cs`, `Face.cs`)

Las poses son lugares, no ángulos: dónde están las caderas y dónde apoyan manos y pies; las articulaciones salen de ahí. La cabeza se hornea una vez en el editor (`HeadBake.cs`). La bufanda y el zurrón son hilos con integración de Verlet (`Threads.cs`) que se apartan de cabeza, espalda y brazos.

## Cámara (`Eye.cs`)

Sigue con muelles, mira hacia el siguiente salto, se aleja en los largos y se calma al colgar. No deja piedra entre ella y el mensajero, y limita cuánto puede acelerar su giro. En lo alto del pilar y en el puente abre el plano, y al sonar la campana da una vuelta de 9 segundos. El ratón manda siempre.

## Escenario y sonido

La mampostería (`Core/Masonry.cs`, `Core/Dressing.cs`) viste las cajas sin separarse de los agarres más de 3 cm. Las sombras redondas de manos y pies (`Blobs.cs`) completan el mapa de sombras. Los sonidos (`Sound.cs`) son ruido y ondas generados al empezar, y no suenan hasta el primer clic; el volumen y el silencio están en el panel.

## Medidas

En la versión de Windows, con el piloto automático.

| Medida | Valor |
|---|---|
| Agarres encontrados / sitios del grafo | 92 / 1356 |
| Intel UHD integrada, 1280x720 | 78 a 93 fps de media en ventanas de 5 s; peor fotograma 50 ms |
| GeForce GTX 1660 Ti, 1600x900 | 240 a 310 fps |
| Dibujado | 150 a 212 llamadas, unas 83 de cambio de estado, 0,56 a 0,84 millones de triángulos con sombras |
| Carga | 4,6 a 5,5 s; el primer arranque tras compilar puede pasar de 30 s |
| Piedra junto a los agarres | se desvía como mucho 1,86 cm de su caja |

## Límites

- No se ha probado en WebGL ni se ha jugado a mano una partida completa: las comprobaciones son con tests y con el piloto automático.
- Con la integrada quedan fotogramas sueltos de 30 a 50 ms. En una medida con el equipo ocupado por otros programas hubo tramos de 10 fps; al repetirla no aparecieron.
- El nivel está hecho de cajas: no hay bordes curvos ni inclinados.
- La cámara puede quedar a menos de 1,5 m en sitios estrechos.

## Para hacer imágenes

`-pkStill -pkPilot 25.3` deja la escena quieta en ese segundo del recorrido; `-pkYaw`, `-pkPitch` y `-pkDist` fijan la cámara; `-pkStride` enseña una zancada en seis imágenes; `-pkStats` escribe las medidas en el registro cada 5 s.
