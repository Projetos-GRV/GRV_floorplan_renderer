# GRV Floorplan Renderer

Ferramenta do GRV que transforma a planta 2D de um cômodo em um ambiente 3D no Unity.

A planta é desenhada num editor em Python. O usuário informa a largura e o comprimento do cômodo e marca portas e móveis num grid em que cada célula vale 10 cm, dizendo a altura de cada objeto. Objetos desenhados sobre outros ficam apoiados em cima deles, como um abajur sobre a mesa de cabeceira.

Ao concluir, o editor salva a planta em JSON e o Unity monta o cômodo a partir desse arquivo: piso, paredes com 2,7 m de pé-direito, vãos de porta e modelos 3D dos móveis ajustados às medidas da planta. O cômodo pronto aparece numa câmera orbital, que pode ser girada e aproximada pela interface.
