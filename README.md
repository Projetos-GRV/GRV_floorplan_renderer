# Quick Room

Quick Room is a Virtual Reality room editor for the Meta Quest 3, built in Unity. The user lays out a room on a floating miniature using only the controllers, then walks into the same room at real scale.

<p align="center">
  <img src="imgs/real_scale.jpg" width="1080" />
</p>

## How it works

- Miniature editor:
The room appears as a miniature on a floating board, with a grid of 10 cm cells. Dragging the corner of the board resizes the room from 1 to 10 m on each side.

- Catalog:
A menu on the left controller lists the furniture by category. The chosen object follows the controller ray as a preview, green where it fits and red where it collides. The trigger places it and the A button rotates it by 45°.

- Real scale:
A menu button moves the player into the room at its real size, with walls, door openings and every object in place. Objects can also be placed and edited from there.

- Online models:
The import tab searches the free libraries Poly Haven and Poly Pizza. A downloaded model goes to the catalog and works like the built-in ones.

<p align="center">
  <img src="imgs/editor_overview.jpg" width="1080" />
</p>

## Features

### Editing

- Objects snap to the grid and can be moved with the ray or by touching them with the controller.
- An object that fits on top of another rests on it, like a lamp on a bedside table, and moves with it.
- Selecting an object opens a panel to change its width, depth, height and rotation, or remove it.
- The room is saved on the headset after every change.

<p align="center">
  <img src="imgs/real_scale_editing.jpg" width="1080" />
</p>

### Online models

- Search with the virtual keyboard or with shortcuts (chair, sofa, table, shelf, lamp, plant).
- Poly Haven models arrive at their real size. The author and license of each model appear in its properties panel.
- Poly Pizza needs a free API key, saved in `Assets/Resources/polypizza_key.txt` (ignored by git).

<p align="center">
  <img src="imgs/import.jpg" width="640" />
</p>

## Running

Open the project with Unity 6000.3.13f1 and the Android module. In the Editor, the XR Device Simulator drives the headset and controllers. To run on the Quest 3, switch the platform to Android and use Build And Run.

## Authors

- Piedro Rockembach Nunes
