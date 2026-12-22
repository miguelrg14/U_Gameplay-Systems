# 08 · Motion matching

Escena `MM_MotionMatching` · código en `Project/Assets/08_MotionMatching`.

## Idea

Una máquina de estados de animación crece con cada caso: andar, correr, girar, frenar girando… Motion matching no tiene
estados. Guarda minutos de movimiento seguidos y, diez veces por segundo, busca el fotograma **más parecido a ahora** que
además **está a punto de ir donde quiere el jugador**. Salta ahí y disimula el salto.

## Qué se compara

27 números por fotograma, vistos desde el cuerpo:

| Grupo | Números |
|---|---|
| Posición y velocidad de los pies | 12 |
| Velocidad de la cadera | 3 |
| Dónde estará en 1/3, 2/3 y 1 s | 6 |
| Hacia dónde mirará entonces | 6 |

Cada grupo se divide por lo que varía y se multiplica por un peso. *Keep the pose* y *Obey the player* cambian esos pesos.

## Buscar deprisa

Los fotogramas se agrupan en cajas de 64 y de 16 (mínimo y máximo de cada número). Si la caja entera está más lejos que lo
mejor encontrado, no se mira dentro. El resultado es **el mismo** que mirarlo todo.

Con 32.400 fotogramas (.NET 8, consultas al azar): 0,19 ms con cajas y 0,77 ms sin ellas. En la demo, partiendo de lo que ya
se está haciendo, mira unos 200 fotogramas y tarda alrededor de 0,1 ms.

## Que no se note

- **Inercia** (Bollo, 2018): al saltar se guarda la diferencia de pose y de velocidad, y un muelle la apaga. No hay que
  mezclar dos animaciones. Velocidad máxima de una mano: 4,5 m/s con ella y 31,6 m/s sin ella.
- **Pies sujetos**: un pie apoyado no se mueve hasta que se levanta. Deslizamiento medio: 0,7 cm/s frente a 25 cm/s.
- **Tirón**: el cuerpo sigue la animación, que nunca va exactamente donde se pide. Se corrige sin pasar de una parte de lo
  que ya se mueve. Distancia media a lo pedido: 7 cm.

## De dónde sale el movimiento

**No es captura.** `MotionData` lo genera: alguien recibe órdenes al azar (como las *dance cards* de una sesión de captura),
los pies se plantan en el suelo y el cuerpo pasa por encima. Son 12 tomas de 45 s sin etiquetas. El resto del sistema no lo
sabe: con una captura real cambiaría solo esa clase.

## Limitaciones

- La pose son 22 números (cadera, tronco, pies y manos) y las rodillas y codos salen por IK. Con captura serían giros de huesos.
- Solo anda, corre, gira y para en suelo llano. No hay pasos laterales.

## Referencias

- Simon Clavet, *Motion Matching and The Road to Next-Gen Animation*, GDC 2016.
- David Bollo, *Inertialization: High-Performance Animation Transitions in Gears of War*, GDC 2018.
- Daniel Holden y otros, *Learned Motion Matching*, SIGGRAPH 2020, y su blog *theorangeduck*.
