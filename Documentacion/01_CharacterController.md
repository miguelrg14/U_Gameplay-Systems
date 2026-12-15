# 01 · Controlador de personaje

Escena `CC_CharacterController` · código en `Project/Assets/01_CharacterController`.

## Idea

Un controlador **cinemático**: la cápsula no tiene `Rigidbody` ni recibe fuerzas. Cada fotograma se calcula
el desplazamiento deseado y se "barre" la cápsula por el mundo con `Physics.CapsuleCast`. Así el personaje
hace exactamente lo que dice el código, sin rebotes ni empujones del motor de física.

Dos clases en `Scripts/Core`:

| Clase | Papel |
|-------|-------|
| `KinematicMotor` | Mueve la cápsula: barrido, deslizamiento, escalones, *snap* al suelo, sondeo del suelo, despenetración |
| `CharacterBrain` | Convierte la entrada en velocidad: aceleración, gravedad, salto, *coyote time*, *buffer* de salto, plataformas |

## Barrer y deslizar (*collide and slide*)

    repetir hasta 5 veces:
        barrer la cápsula en la dirección que queda
        avanzar hasta el impacto menos una piel (1,5 cm)
        lo que falta = lo que falta proyectado sobre el plano tocado
        si se toca un segundo plano y se vuelve contra el primero: seguir solo la arista común

- La **piel** evita empezar el siguiente barrido dentro de una superficie: `CapsuleCast` ignora lo que ya
  solapa al empezar.
- **Suelo o pared**: una superficie es suelo si su inclinación es ≤ el límite (50°). Andando, una superficie
  más empinada se trata como pared vertical (se usa solo la parte horizontal de su normal). Por eso ninguna
  entrada puede empujar la cápsula por una rampa de 55°.
- **Despenetración**: si algo se mete dentro de la cápsula (un ascensor que sube, aparecer dentro de una caja),
  `Physics.ComputePenetration` da la dirección y la distancia para sacarla.

## Escalones

Si una pared frena el movimiento estando en el suelo:

1. subir la cápsula la altura de escalón (o hasta el techo);
2. repetir la parte horizontal del movimiento;
3. bajar hasta lo que haya debajo.

Se acepta solo si se aterriza en suelo transitable, más lejos que sin escalón, y si la **altura real** del
escalón no pasa del límite.

Primer fallo que encontré: con un escalón de 0,5 m y altura máxima 0,4 m, la cápsula aterrizaba sobre el
**canto redondeado**, a media altura. Desde ahí la normal redondeada del canto parecía una rampa, y el
personaje subía la escalera entera. Arreglo:
- medir la altura del escalón con un rayo vertical justo detrás del punto de apoyo;
- en el suelo, usar la normal de la cara de debajo (otro rayo), no la normal redondeada del contacto.

## *Snap* al suelo

Andando (sin saltar), tras cada movimiento se busca suelo hasta 0,45 m por debajo y se baja la cápsula hasta
él. Sin esto, bajar una escalera o pasar una cresta son pequeñas caídas. El test lo cuenta: con *snap*, 0
fotogramas en el aire bajando cinco escalones de 0,25 m; sin *snap*, más de 10.

## Salto

- Velocidad inicial `v = √(2 g h)`.
- La gravedad se integra **exacta** en cada paso: `Δy = v·dt − ½ g dt²`. El pico queda a la altura pedida
  a cualquier tasa de fotogramas (test: ±2 %).
- Soltar el botón mientras sube multiplica la gravedad por 2,5: un toque da un saltito.
- *Coyote time* (0,1 s): se puede saltar justo después de salir de un borde.
- *Buffer* (0,12 s): pulsar justo antes de aterrizar salta al aterrizar.
- Al tocar techo se anula la velocidad hacia arriba.

## Plataformas móviles

`MovingPlatform` guarda su matriz antes y después de cada paso. Un punto montado en ella se transporta con
`actual · anterior⁻¹ · punto`, que sirve igual para traslación y giro. El personaje gira con la plataforma, y
al saltar conserva su velocidad (saltar desde un ascensor que sube llega más alto).

## La demo

- Recorrido: escaleras de 0,2 / 0,35 / 0,55 m, rampas de 20° / 40° / 55°, ascensor a una cornisa de 4 m,
  suelo giratorio, lanzadera, túnel con techo a 2 m, una cuña en V, escombros y una cresta de 15°.
  Lo que no se puede subir está en rojo.
- El rastro: verde en el suelo, naranja en el aire, marcas azules donde subió un escalón.
- Panel: límite de pendiente, altura de escalón, *snap*, velocidad, salto, gravedad, y el estado del motor.
- Piloto automático: recorre el circuito; si no llega a un punto a tiempo, pasa al siguiente.

## Tests (`Gameplay.CharacterController.Tests`)

- Rampas: 30° se sube hasta arriba; 60° es pared.
- Escalones: 0,3 m se suben; 0,5 m no; sin *step-up* ni 0,3 m.
- Un movimiento de 40 m contra una pared de 5 cm se para a una piel de ella.
- Deslizar contra una pared conserva toda la componente paralela.
- *Snap* bajando escaleras (ver arriba).
- Pico de salto ±2 %, y el techo lo corta.
- Lanzadera y disco giratorio transportan al jinete (5 cm, 1°).
- Una cápsula creada dentro de una caja sale de ella.

## Ideas tomadas

Sebastian Lague, *First Person Controller* (`R14`) y *Controller Challenge* (`R08`). El deslizamiento sigue a
Kasper Fauerby, *Improved Collision detection and Response* (2003).
