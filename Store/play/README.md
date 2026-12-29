# Visuels Play Store

- `icon_512.png` : icône de l'app (Mend, variante a, voir `roguelike-cartes/art/icone/README.md`).
- `feature_graphic.png` : bannière 1024×500.
- `screenshot_1.png` à `screenshot_5.png` : captures de téléphone en 1080×1920, avec légende en anglais.

Les captures viennent du proto (`roguelike-cartes/proto`, `?unlock=all`), rendues dans un Edge sans écran à 360×640 CSS et à la densité 3. `compose.html` ajoute les légendes avec les polices du jeu (Anton, Special Elite), et `run.mjs` pilote Edge par le protocole DevTools. Les chemins `file:///` de `compose.html` pointent vers le dossier de travail d'origine : il faut les adapter avant de régénérer.
- `tablette/tablet_1.png` à `tablet_5.png` : les cinq captures du téléphone en 1440×2560 (9:16), pour les tablettes 7 et 10 pouces. Le jeu est verrouillé en portrait.
- `pliable/` : quatre visuels pour appareils pliables, `fold_1_1x1` (1440×1440), `fold_2_4x3` et `fold_4_4x3` (1920×1440), `fold_3_10x16` (1200×1920). Modèles `fA` à `fD` dans `compose.html`.
