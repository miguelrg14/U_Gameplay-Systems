# 03 · Rover

Escena `RV_Rover` · código en `Project/Assets/03_Rover`.

## Idea

Un vehículo sin `WheelCollider`: un `Rigidbody` (el chasis) y seis rayos verticales, uno por rueda. Todas
las fuerzas las calcula `RaycastVehicle`, en `FixedUpdate`, antes de que avance la física (paso de 0,01 s).

## Muelle y amortiguador

Por cada rueda:

    rayo desde el anclaje hacia abajo, de largo (reposo + radio)
    compresión x = (reposo + radio) − distancia al suelo
    F = k·x + c·ẋ   (a lo largo del "arriba" del chasis, nunca negativa: un muelle no tira del suelo)

- **c desde ζ**: `c = 2 ζ √(k m)`, con m = masa / 6 (lo que carga cada muelle). ζ = 1 vuelve al reposo sin
  rebotar; ζ < 1 oscila.
- **ẋ** se toma de la velocidad del chasis en el anclaje, proyectada sobre su "arriba". Al principio la
  calculaba como (x − x_anterior) / dt. En el primer fotograma de contacto x_anterior es 0, así que salía una
  velocidad enorme y el amortiguador daba un golpe hacia arriba. El test de amortiguamiento crítico lo detectó.
- Frecuencia propia `f = √(k/m) / 2π` = 2,25 Hz; hundimiento en reposo `m g / (n k)` = 4,9 cm.

## Neumáticos

En el punto de contacto, con la dirección de la rueda (girada si es delantera o trasera) proyectada sobre el
suelo:

- **lateral**: `−v_lateral · agarre`, frena el derrape;
- **longitudinal**: motor (repartido entre las ruedas apoyadas, se apaga al llegar a la velocidad máxima),
  freno (`−v · agarre_freno`) y resistencia a la rodadura;
- **círculo de fricción**: la suma no pasa de `μ · N`. Una rueda sin carga no agarra.

Las ruedas delanteras y traseras giran en sentidos opuestos (como el rover real): gira más cerrado.

## Prueba de caída

Botón o tecla T: el rover se suelta 60 cm por encima de su altura de reposo, sobre la zona plana del centro.
La gráfica es la altura en cm durante 3 s. Se mide **rebote / hundimiento** y se compara con el oscilador
ideal, `e^(−ζπ/√(1−ζ²))`:

| ζ | Medido | Ideal |
|---|--------|-------|
| 0,5 | 15 % | 16 % |

La diferencia viene de que el muelle no puede tirar: si al rebotar el amortiguador pide fuerza negativa, se
queda en 0.

## Límite del rayo vertical

Un rayo vertical solo ve lo que tiene debajo, no una roca delante. En la primera versión había rocas de hasta
1 m: el chasis chocaba de frente, quedaba montado encima y las ruedas colgaban (2 de 6 apoyadas). Ahora las
rocas caben bajo el chasis (0,75 m de altura libre), y el piloto automático da marcha atrás si se atasca. Para
obstáculos de frente harían falta *sphere casts* o colisionadores de rueda.

## Tests (`Gameplay.Rover.Tests`)

Cada test usa la física en modo script (`Physics.Simulate`). Cada rover va en un mundo propio: un paso de
simulación mueve todos los cuerpos de la escena.

- En reposo, compresión media = m g / (n k) ± 3 %, y la altura del chasis es la prevista.
- ζ = 0,2: rebote / hundimiento ≈ `e^(−ζπ/√(1−ζ²))`, extremos separados medio periodo amortiguado (5 %).
- ζ = 1, soltado 3 cm por encima: baja al reposo sin pasarse.
- El agarre lateral para un derrape de 3 m/s en 1 s; sin agarre sigue deslizando.
- A fondo va recto; con el volante a la derecha gira a la derecha.
- Con freno, aguanta en 15° y desliza en 50° (μ = 1).
- Una rueda en el aire no empuja nada.

## Idea tomada

Sebastian Lague, *Spirit Rover* (`R38`).
