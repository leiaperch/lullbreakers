/**
 * Exporte les résultats du simulateur JS (proto/tools/simulate.js, lecture seule) sur des graines fixes vers
 * Assets/Tests/Engine/Golden/sim-rates.json. SimulatorTests.cs rejoue les mêmes runs avec le bot C# et compare run par run.
 *
 * Usage : node tools/golden/sim-rates.mjs [chemin du dossier proto]
 * Le source de simulate.js est copié sans son code d'exécution (tout ce qui suit `series`), puis importé depuis un dossier temporaire.
 */
import { copyFileSync, mkdirSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';

const here = dirname(fileURLToPath(import.meta.url));
const protoRoot = resolve(process.argv[2] ?? join(here, '..', '..', '..', 'roguelike-cartes', 'proto'));
const OUT_FILE = join(here, '..', '..', 'Assets', 'Tests', 'Engine', 'Golden', 'sim-rates.json');
const CHAMPION_IDS = ['rasp', 'keena', 'lathe', 'bodge', 'mend', 'rally', 'fray', 'tarry', 'crank', 'pager', 'silt'];
const RUNS = 150;
const FIRST_SEED = 1000;
const CUT_MARKER = 'function runTurns(r)';
const SERIES = [
  { name: 'reference', ctx: {} },
  { name: 'random', ctx: { play: 'random', reward: 'random', camp: 'rest' } },
  { name: 'skip', ctx: { reward: 'skip', camp: 'rest' } },
  { name: 'rehearse', ctx: { camp: 'rehearse' } },
];

const source = readFileSync(join(protoRoot, 'tools', 'simulate.js'), 'utf8');
const cut = source.indexOf(CUT_MARKER);
if (cut < 0) throw new Error('simulate.js : repère de coupe introuvable');
const body = `${source.slice(0, cut)}\nexport { playRun, BASE };\n`;

const results = {};
const dir = mkdtempSync(join(tmpdir(), 'lb-sim-'));
try {
  copyFileSync(join(protoRoot, 'tools', 'simBots.js'), join(dir, 'simBots.js'));
  for (const champion of CHAMPION_IDS) {
    process.argv = [process.argv[0], 'simulate', String(RUNS), `--champion=${champion}`];
    process.env.LB_ENGINE = pathToFileURL(join(protoRoot, 'src', 'engine') + '/').href;
    const file = join(dir, `sim-${champion}.mjs`);
    writeFileSync(file, body);
    const { playRun, BASE } = await import(pathToFileURL(file).href);
    results[champion] = SERIES.map(({ name, ctx }) => ({
      name,
      runs: Array.from({ length: RUNS }, (_, i) => {
        const seed = FIRST_SEED + i;
        const r = playRun(seed, { ...BASE, ...ctx });
        return `${seed}|${r.win ? 1 : 0}|${r.voice}|${r.fights.length}|${r.picks.join(',')}|${r.stats.turns}|${r.stats.fullBars}`;
      }),
    }));
  }
} finally {
  rmSync(dir, { recursive: true, force: true });
}
mkdirSync(dirname(OUT_FILE), { recursive: true });
const scenarios = CHAMPION_IDS.flatMap((champion) => results[champion].map((s) => ({ name: `${champion}-${s.name}`, champion, series: s.name, runs: s.runs })));
writeFileSync(OUT_FILE, `${JSON.stringify({ source: 'roguelike-cartes/proto/tools/simulate.js', scenarios }, null, 1)}\n`);
for (const s of scenarios) {
  const wins = s.runs.filter((r) => r.split('|')[1] === '1').length;
  console.log(`${s.name} : ${wins}/${RUNS} victoires`);
}
