# Traces dorées du moteur

`golden.mjs` importe le moteur JS du prototype (`roguelike-cartes/proto/src/engine`, en lecture seule), joue 40 combats de Rasp à graine fixe avec un bot déterministe, et écrit `Assets/Tests/Engine/Golden/rasp-traces.json`.

```powershell
node tools/golden/golden.mjs [chemin du dossier proto]
```

- Une ligne par action : `action -> statut | événements | mesure | état du combat`.
- Bot `greedy` : première carte jouable sur le premier ennemi. Bot `random` : carte, cible et fin de tour tirées avec le `Rng` du moteur (`botSeed`).
- Les scénarios font varier la graine, le deck (départ de Rasp plus 0 à 8 récompenses), le groupe d'ennemis (3 tables) et la Voix de départ (60 ou 200).
- Le format des lignes et l'algorithme du bot sont dupliqués dans `GoldenTraceTests.cs` : modifier l'un oblige à modifier l'autre.
- Régénérer le JSON après tout changement du moteur JS, puis relancer les tests EditMode.
