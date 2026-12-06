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

## Interface

- Portrait forcé, uGUI construit par code (une seule `GameApp`, aucune scène à remplir), police intégrée, fond noir, contour blanc, accent ambre, boutons rectangulaires.
- Cibles tactiles de 80 px et plus sur un canevas de 1080 x 1920. L'état n'est jamais porté par la seule couleur (texte « SOLD », « not enough », « (temp) »).
- Le jeu est en anglais, comme la spec.

## Absent de cette version

- Art, animations, son et musique.
- Méta-progression, partage, réglages, localisation.
- Pools de rencontres propres à chaque quartier, effets de Volume.
- Équilibrage : les champions de soutien (Mend, Rally) et le bot de test ne se battent pas à armes égales, les chiffres sont des valeurs de départ.
- Amélioration de carte (voir Jam et Répétition ci-dessus).

## Vérifié et non vérifié

- 808 tests verts sous Unity (EditMode), dont un parcours complet de l'interface par clics pour chacun des six champions.
- L'APK est construit en ligne de commande ; il n'a pas été lancé sur un appareil ni un émulateur.
