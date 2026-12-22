# 10 · Creador de personajes

Escena `CC_CharacterCreator` · código en `Project/Assets/10_CharacterCreator`.

## Idea

Un creador normal parte de un modelo con decenas de deformaciones esculpidas a mano, y cada prenda necesita las suyas. Aquí
no hay modelo: la persona es una **fórmula de distancia** (`Body.SkinAt`), con 20 medidas y unas 60 piezas redondas que se
funden entre sí.

## Del número a la malla

1. `Body` calcula huesos y piezas desde los genes. Izquierda y derecha son iguales: la fórmula mira `|x|`.
2. `Skinner` la cubre de triángulos con *surface nets*: un punto por celda cruzada, en la media de sus cruces. Se saltan
   bloques lejos de la superficie y solo se calcula una mitad.
3. Las normales salen de cuatro consultas a la fórmula (tetraedro). La sombra ambiental también: al separarse de la piel
   por la normal, en un pliegue la distancia crece menos de lo que se avanza.
4. Cada punto se ata a los huesos de los que está más cerca en proporción a su grosor, `1 / (d / grosor)⁶`.

## Ropa

Una prenda es la misma distancia, un poco más fuera y recortada: `max(torso − grosor, bajo − y)`. Por eso sirve a cualquiera
sin ajustes. Las que caen (falda, capa) tienen fórmula propia unida a la del tronco. Cada prenda es una malla aparte para
que los bordes sean nítidos.

**Lección**: una lámina más fina que una celda sale agujereada. Donde no se ve el interior, la prenda es maciza.

## Tirar de la piel

Al pinchar un punto se pregunta a la fórmula cuánto lo mueve cada gen: `−∂f/∂gen`. El tirón se reparte por mínimos
cuadrados: cada gen recibe en proporción a lo que mueve. Los que llegan a su tope dejan el resto a los demás. Como la
relación solo es recta para tirones pequeños, se mira dónde quedó la piel y se corrige dos veces.

Los genes del cuerpo no responden en la cara, o tirar de una nariz haría un gigante.

## Rendimiento

Mientras algo cambia se usa una malla 2,1 veces más gruesa; al parar, la buena (90 000–140 000 puntos). En escritorio cada
prenda va en un hilo; en web solo hay uno, y se hace una prenda por fotograma.

## Pendiente

- La falda y la capa siguen a los huesos; no hay simulación de tela.
- Expresiones: solo hay parpadeo y mirada.

## Referencias

- Inigo Quilez, *Distance functions* y *Smooth minimum*.
- Sarah Frisken, *Constrained Elastic Surface Nets* (1998).
