# Décisions par défaut

Léïa a demandé de trancher selon la spec et de tout noter. Chaque ligne dit ce qui a été choisi et où la spec (`..\roguelike-cartes\docs\carte-de-run.md`) laissait le choix ou ne couvrait pas le cas. Toutes les valeurs chiffrées sont des `[PLACEHOLDER]` à équilibrer.

## Carte de run

| Sujet | Choix |
|---|---|
| Format jouable | `MapConfig.Playable()` : 5 carrefours par quartier, fenêtre d'élite aux carrefours 3 à 4, repos complet à 2 fois le prix de base. `MapConfig.Default` (8 carrefours) reste celui des tests d'origine. |
| Quartiers | Un seul quartier jouable de bout en bout, boss à la fin. Les pools de rencontres par quartier restent ceux du prototype. |
| Feu de camp | Repos (soigne un pourcentage de la Voix max), Coupe (retire toutes les copies d'une carte), Repos complet (toute la Voix contre de l'or). Un dernier feu est imposé avant le boss. |
| Sauvegarde | Graine et journal d'actions rejoués au chargement. Sauvegarde à chaque action et à la mise en pause de l'appli, effacée à la fin de la partie. |

## Receleur (boutique)

- 5 cartes, plus un allié une fois sur deux. Prix : 40 (commune), 70 (peu commune), 110 (rare), 120 (allié).
- « Répétition » (retirer une carte) à 50 or, une fois par visite. Le moteur n'a pas de système d'amélioration de carte : l'effet est le retrait, comme dans le prototype.

## Événements

| Événement | Choix et écart avec la spec |
|---|---|
| Jam | Perdre 8 Voix, gagner 60 or. La spec parle d'améliorer 2 cartes : impossible sans système d'amélioration. |
| Haut-parleur | +5 Voix max seulement (l'effet Lull est abandonné). |
| Radio | Une rare parmi 3, plus une carte Statique permanente. |
| Cassette | Une peu commune parmi 3. |
| Contrôle | Payer 40 or ou combattre deux Recrues de patrouille sans récompense. |
| Repas | Soigner 20 ou retirer une carte. |

## Interface (reprise du prototype web)

- Portrait forcé, uGUI construit par code (`GameApp`, aucune scène), canevas 1080 x 1920. Cibles tactiles de 70 px et plus.
- Style zine du proto : papier #EFECE4 et #CFCABE, encre #0D0D0D, scotch #D9D1B4, béton en fond, accent par champion. `PaperGraphic` (Assets/Scripts/Game/Zine.cs) dessine le papier aux bords du haut et du bas déchirés, avec une texture de grain générée en code. Les lettres découpées (marque, noms de cartes) sont des tuiles papier ou encre inclinées. Les boutons sont en papier, trait d'encre et ombre dure ; le bouton principal prend l'accent du champion.
- Polices : Anton (titres), Special Elite (texte), Permanent Marker (feutre), sous licence OFL, tirées de @fontsource et rangées dans `Assets/Resources/Fonts`.
- Écarts voulus avec le proto : la carte de run, le receleur et les événements n'existent pas dans le proto (route à points avec portes en polaroïd selon `docs/carte-de-run.md`, sans l'animation d'encrage) ; un appui sur une carte la soulève, un second la joue (comme le proto) mais sans glisser-déposer ; l'interrupteur de son est actif par défaut, le proto le coupe par défaut à cause de l'autoplay des navigateurs ; le texte « Play the bar » remplace « End turn ».
- Combat, titre et aide sont posés en coordonnées du proto (CSS à 390 px x 2,769) : voir HANDOFF.md pour les écarts restants (titre sans défilement, pas de dialogue d'entraînement, quartier à la place de « Fight n of 3 »). Les écrans absents du proto (carte, récompense, camp, receleur, événement, fin) restent en papier zine.

## Art et import

- Textures ASTC : 8x8 pour les illustrations (cartes, ennemis, lieux), 6x6 pour les champions et l'interface ; recadrages et fonds transparents préparés par `tools/art/prepare_art.py`. Mipmaps coupées.
- Icône Android : Mend (art/icone/mend_icone_a.png) en premier plan de l'icône adaptative sur noir uni, même image pour les icônes classique et ronde ; copie 512 pour le Play Store dans `Store/`. Appliquée par `Lullbreakers.EditorTools.AppIcon.Apply`.

## Son

- Boucles du proto en Vorbis qualité 0,4, CompressedInMemory (surcharge Android), 161 fichiers, environ 17 Mo.
- `BandPlayer` rejoue la grille du proto : 96 BPM, cycle de 16 mesures, variantes A/B/A/C par tranche de 4, coupure aux mesures 8 et 16, batterie retirée aux mesures 9 à 12, montée et chute, remplissage de victoire, gains par couche. La logique de grille est testée sans audio (`BandTests`).
- Pas repris : notes synthétisées par carte, sons de ville, lecture du morceau enregistré en fin de tour, mode chanson de Mend, surge, ronronnement de Lull.

## Absent de cette version

- Animations (encrage de la carte, secousses, tour des ennemis), glisser-déposer des cartes.
- Méta-progression, partage, réglages, localisation.
- Pools de rencontres propres à chaque quartier, amélioration de carte.
- Équilibrage : valeurs de départ.

## Vérifié et non vérifié

- 831 tests EditMode verts sous Unity, dont le parcours complet de l'interface pour les six champions.
- L'APK se construit en ligne de commande. Il n'a pas été lancé sur un appareil : la musique n'a jamais été écoutée, la continuité des boucles Vorbis n'est pas vérifiée, `BandPlayer` n'a pas tourné en mode jeu.
- Les captures Unity (menu, carte, combat) viennent de `Lullbreakers.EditorTools.Screenshots.Capture`.

## Combat, carte et captures (2026-12-07)

- Pédale, cadran et cellules du VU : sprites générés en code (SDF), pas de fichier image, pour rester net à toute taille.
- Carte : suit « La route » de `docs/carte-de-run.md`. Le tracé est un maillage d'encre (Catmull-Rom, tirets, fondu, ondulation) et non des segments d'image.
- Receleur et événement : illustrés par les images de lieu existantes ; la capture force une run à 400 de voix pour les atteindre.
- Comparaison avec le proto : par relevé de rectangles à 390 px (même graine), pas par superposition d'images.
