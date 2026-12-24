# Documentación · Gameplay Systems

Apuntes de estudio de cada demo: qué técnica es, de dónde sale, qué he hecho distinto y qué queda por hacer.

## Método de trabajo

1. Ver el vídeo o leer el artículo de referencia.
2. Leer el código original **solo como referencia** (los repos de Sebastian Lague están en
   <https://github.com/SebLague>).
3. Cerrar el original y escribir la demo desde cero en este repo: núcleo en C# puro (`Scripts/Core`), un
   MonoBehaviour con `[DemoScene("Nombre")]` y tests EditMode que **midan** algo.
4. Añadir algo que el original no tenga y contarlo en el README.
5. Registrar la demo en `_Menu/Scripts/DemoCatalog.cs` y ejecutar **Lab → Rebuild scenes and build settings**.

## Hoja de ruta

| # | Demo | Referencia | Qué aporto yo |
|---|------|------------|---------------|
| 01 | Controlador de personaje | Lague, *First-person-controller* (`R14`), *controller-challenge* (`R08`); Fauerby (2003) | Barridos de cápsula, altura real del escalón medida con un rayo, *snap* al suelo, plataformas que giran; todo con tests |
| 02 | Caminos Bézier | Lague, *Path-Creator* (`R27`); Wang et al. (2008) | Longitud de arco por Gauss-Legendre + Newton, marcos de rotación mínima con el giro del lazo repartido, Frenet para comparar |
| 03 | Rover | Lague, *Spirit-Rover* (`R38`) | Muelles por rayo con razón de amortiguamiento, círculo de fricción, prueba de caída medida contra la teoría |
| 04 | IK | Lague, *Cloth-and-IK-Test* (`R05`); FABRIK | FABRIK contra CCD medidos, límites de articulación, andador de cuatro patas con pasos procedurales |
| 05 | Juego de programar | Lague, *Coding-Game* (`R07`); *Crafting Interpreters* | Lenguaje propio: tokenizador, parser, compilador a bytecode y máquina de pila por porciones; errores con línea |
| 06 | Netcode con rollback | Cannon, *GGPO*; Fiedler, *Deterministic Lockstep* | Dos máquinas y su red simulada en una pantalla, coma fija, tres estrategias comparadas, detección de desincronía por suma de comprobación |
| 07 | Habilidades y efectos | Unreal *Gameplay Ability System* | Todo son datos, etiquetas con familia, atributos sin restos, ensayo de 280 combates para medir cada habilidad |
| 08 | Motion matching | Clavet (GDC 2016); Bollo (GDC 2018); Holden (2020) | Movimiento generado por código, búsqueda exacta con cajas, inercia y pies sujetos medidos con y sin |
| 09 | Habilidades y experiencia | Schreiber y Romero, *Game Balance* | Ficha sin nada guardado, bonificaciones según la situación, rutina que enseña cada vez menos, héroe en una línea de texto |
| 10 | Creador de personajes | Quilez, *Distance functions*; Frisken (1998) | Persona sin modelo: una fórmula de distancia, ropa que sirve a cualquiera, moldear tirando de la piel |
| 11 | Inventario | Vose (1991); inventarios de rejilla | Cosas con forma, ordenar, planes de fabricación, botín con probabilidades comprobadas |
| 12 | Portales | Vídeo de Sebastian Lague, solo la idea | Escrito desde cero: recursión con stencil, puertas de distinto tamaño, gravedad propia de cada cuerpo, luz calculada al empezar |
| 13 | Parkour | Jakobsen, *Advanced Character Physics* (2001), para los hilos | Agarres hallados en la geometría, grafo de movimientos, saltos resueltos, cuerda, cámara propia y piloto automático |
| 14 | Cámaras | Haigh-Hutchinson, *Real-Time Cameras* (2009); Mascelli, *The Five C's of Cinematography* | Sistema propio completo: director, fundidos que no pierden al personaje, sondas, cine automático puntuado, todo medido |

- [01 · Controlador de personaje](01_CharacterController.md)
- [02 · Caminos Bézier](02_BezierPaths.md)
- [03 · Rover](03_Rover.md)
- [04 · Cinemática inversa](04_InverseKinematics.md)
- [05 · Juego de programar](05_ProgrammingGame.md)
- [06 · Netcode con rollback](06_RollbackNetcode.md)
- [07 · Habilidades y efectos](07_Abilities.md)
- [08 · Motion matching](08_MotionMatching.md)
- [09 · Habilidades y estrellas](09_Skills.md)
- [10 · Creador de personajes](10_CharacterCreator.md)
- [11 · Inventario](11_Inventory.md)
- [12 · Portales](12_Portals.md)
- [13 · Parkour](13_Parkour.md)
- [14 · Cámaras](14_Cameras.md)
