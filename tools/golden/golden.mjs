/**
 * Exporte des traces de combat du moteur JS du prototype (lecture seule) vers
 * Assets/Tests/Engine/Golden/<champion>-traces.json (rasp, keena, lathe, bodge, mend, rally, fray, tarry, crank, pager). Les tests EditMode rejouent les mêmes
 * scénarios en C# et comparent ligne à ligne.
 *
 * Usage : node tools/golden/golden.mjs [chemin du dossier proto]
 * Le format d'une ligne est décrit dans tools/golden/README.md ; le bot doit rester identique à GoldenBot.cs.
 */
import { mkdirSync, writeFileSync } from 'node:fs';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';

const here = dirname(fileURLToPath(import.meta.url));
const protoRoot = resolve(process.argv[2] ?? join(here, '..', '..', '..', 'roguelike-cartes', 'proto'));
const engine = (file) => import(pathToFileURL(join(protoRoot, 'src', 'engine', file)).href);

const { Combat } = await engine('combat.js');
const { Rng } = await engine('rng.js');
const {
  CLASSIC_ENCOUNTERS, ENCOUNTER_POOLS, ENEMIES, intentText,
} = await engine('enemies.js');
const { CHAMPIONS: SHOWN_CHAMPIONS, BENCH_CHAMPIONS } = await engine('cards.js');
const CHAMPIONS = { ...SHOWN_CHAMPIONS, ...BENCH_CHAMPIONS };

const OUT_DIR = join(here, '..', '..', 'Assets', 'Tests', 'Engine', 'Golden');
const CHAMPION_IDS = ['rasp', 'keena', 'lathe', 'bodge', 'mend', 'rally'];
const BENCH_IDS = Object.keys(CHAMPIONS).filter((id) => !CHAMPION_IDS.includes(id));
const SCENARIO_COUNT = 40;
const ENEMY_PARTNERS = [null, 'leashedHound', 'soundBaffle'];
const ENEMY_VOICE = 200;
const MAX_STEPS = 400;
const MAX_TURNS = 60;
const MAX_REWARDS = 8;
const POOL_COUNT = 3;
const BOT_SEED_OFFSET = 1000;
const PLAN_SEED_OFFSET = 500;
const LONG_VOICE = 200;
const EARLY_END_ONE_IN = 6;
const FLOAT_OFFSET = 0;

const fmt = (n) => String(n + FLOAT_OFFSET);

function eventsText(events) {
  return events.map((e) => `${e.type}|${e.text ?? ''}`).join(';');
}

function barText(bar) {
  if (!bar) return '-';
  const notes = bar.notes.map((n) => `${n.cardId}@${fmt(n.at)}/${n.span}/${n.ornament ? 1 : 0}/${n.posture}/${n.release}`).join(',');
  return `len${bar.length} [${notes}] s[${bar.silences.join(',')}] h[${bar.hums.join(',')}] ${bar.ally ?? '-'} fe${bar.feedbackEnd ?? '-'} fb${bar.fullBar ? 1 : 0}`;
}

/** Champs de joueur déjà écrits en clair dans le digest ; le reste vient du kit du champion. */
const PLAYER_BASE_KEYS = new Set([
  'voice', 'maxVoice', 'brace', 'mute', 'beats', 'spent', 'slots', 'lull', 'accentNext', 'feedback', 'feedbackMax', 'posture',
]);
const CHAMPION_BASE_KEYS = new Set(['id', 'goLoudSpent']);

/** Valeur d'un champ propre au champion : tableaux `[a;b]`, objets `{k=v,...}` à clés triées, null `null`. */
function plain(value) {
  if (Array.isArray(value)) return `[${value.map(plain).join(';')}]`;
  if (value !== null && typeof value === 'object') {
    return `{${Object.keys(value).sort((a, b) => (a < b ? -1 : a > b ? 1 : 0)).map((k) => `${k}=${plain(value[k])}`).join(',')}}`;
  }
  return String(value);
}

const sortedKeys = (obj, skip) => Object.keys(obj).filter((k) => !skip.has(k)).sort((a, b) => (a < b ? -1 : a > b ? 1 : 0));

/** Champs propres au champion, clés triées, `joueur.clé=valeur` puis `champion.clé=valeur` ; vide pour Rasp. */
function extrasText(s) {
  const parts = [
    ...sortedKeys(s.player, PLAYER_BASE_KEYS).map((k) => `player.${k}=${plain(s.player[k])}`),
    ...sortedKeys(s.champion, CHAMPION_BASE_KEYS).map((k) => `champion.${k}=${plain(s.champion[k])}`),
  ];
  return parts.length ? ` | ex ${parts.join(',')}` : '';
}

function digest(combat) {
  const s = combat.snapshot();
  const p = s.player;
  const hand = s.hand.map((c) => `${c.uid}:${c.id}:${c.cost ?? 'n'}:${c.playable ? 1 : 0}`).join(',');
  const enemies = s.enemies
    .map((e) => `${e.uid}:${e.id}:${e.voice}/${e.maxVoice}:${e.brace}:${e.crack}:${e.mute}:${e.cadence}:${e.intent.kind}:${e.intent.text}:${e.intent.target ?? '-'}`)
    .join(',');
  const ally = s.ally ? `${s.ally.id}:${s.ally.voice}/${s.ally.maxVoice}` : '-';
  const choice = s.choice ? `${s.choice.kind}:${s.choice.options.join(',')}` : '-';
  return `${s.state} t${s.turn} v${p.voice}/${p.maxVoice} b${p.brace} m${p.mute} f${p.feedback} ${p.posture} bt${p.beats} sp${p.spent} sl${p.slots} lu${p.lull} ac${p.accentNext}`
    + ` | hand ${hand} | pile ${s.piles.draw}/${s.piles.discard}/${s.piles.burn}`
    + ` | an ${s.anthems.map((c) => c.id).join(',')} | al ${ally} | en ${enemies} | ch ${choice}${extrasText(s)}`;
}

function line(action, result, bar, combat) {
  const status = result.ok ? 'ok' : `fail:${result.reason}`;
  return `${action} -> ${status} | ${eventsText(result.events)} | ${barText(bar)} | ${digest(combat)}`;
}

/** Choisit l'action suivante ; même algorithme que GoldenBot.cs. */
function nextAction(combat, mode, botRng) {
  const snap = combat.snapshot();
  if (snap.state === 'choosing') {
    const options = snap.choice.options;
    return { kind: 'choose', uid: options[mode === 'greedy' ? 0 : botRng.int(options.length)] };
  }
  const playable = snap.hand.filter((c) => c.playable);
  if (playable.length === 0) return { kind: 'end' };
  if (mode === 'greedy') return { kind: 'play', card: playable[0], enemy: snap.enemies[0] };
  if (botRng.int(EARLY_END_ONE_IN) === 0) return { kind: 'end' };
  const card = playable[botRng.int(playable.length)];
  const enemy = snap.enemies[botRng.int(snap.enemies.length)];
  return { kind: 'play', card, enemy };
}

function buildScenario(championId, index) {
  const seed = index + 1;
  const plan = new Rng(seed + PLAN_SEED_OFFSET);
  const champion = CHAMPIONS[championId];
  const rewards = plan.int(MAX_REWARDS + 1);
  const deck = [...champion.starterDeck];
  for (let i = 0; i < rewards; i++) deck.push(plan.pick(champion.rewardPool));
  const pool = ENCOUNTER_POOLS[index % POOL_COUNT];
  const enemies = plan.pick(pool);
  const mode = index % 2 === 0 ? 'random' : 'greedy';
  const voice = index % 5 === 0 ? LONG_VOICE : 60;
  return { name: `${championId}-${seed}`, seed, champion: championId, voice, deck, enemies, mode, botSeed: seed + BOT_SEED_OFFSET };
}

function runScenario(sc) {
  const combat = new Combat({
    rng: new Rng(sc.seed), deck: sc.deck, enemies: sc.enemies, voice: sc.voice, maxVoice: sc.voice, champion: sc.champion,
  });
  const botRng = new Rng(sc.botSeed);
  const lines = [`open -> ok | ${eventsText(combat.openingEvents)} | - | ${digest(combat)}`];
  for (let step = 0; step < MAX_STEPS && !combat.result && combat.turn <= MAX_TURNS; step++) {
    const action = nextAction(combat, sc.mode, botRng);
    if (action.kind === 'choose') {
      lines.push(line(`choose ${action.uid}`, combat.choose(action.uid), null, combat));
    } else if (action.kind === 'play') {
      lines.push(line(`play ${action.card.uid} ${action.enemy.uid}`, combat.playCard(action.card.uid, action.enemy.uid), null, combat));
    } else {
      const ended = combat.endTurn();
      lines.push(line('end', ended, ended.bar, combat));
      if (combat.result) continue;
      const phase = combat.enemyPhase();
      lines.push(line('enemies', phase, null, combat));
      if (combat.result) continue;
      lines.push(line('start', combat.startTurn(), null, combat));
    }
  }
  return { ...sc, enemies: sc.enemies, result: combat.result ?? 'unfinished', lines };
}

/** Un ennemi seul, puis avec un chien, puis avec un Baffle ; le champion tourne sur les six. */
function buildEnemyScenario(index, enemyIds) {
  const enemyId = enemyIds[index % enemyIds.length];
  const round = Math.floor(index / enemyIds.length);
  const championId = CHAMPION_IDS[(index + round) % CHAMPION_IDS.length];
  const seed = index + 1;
  const plan = new Rng(seed + PLAN_SEED_OFFSET);
  const champion = CHAMPIONS[championId];
  const deck = [...champion.starterDeck];
  const rewards = plan.int(MAX_REWARDS + 1);
  for (let i = 0; i < rewards; i++) deck.push(plan.pick(champion.rewardPool));
  const partner = ENEMY_PARTNERS[round];
  const enemies = partner && partner !== enemyId ? [enemyId, partner] : [enemyId];
  const mode = index % 2 === 0 ? 'random' : 'greedy';
  return {
    name: `enemy-${enemyId}-${round}`, seed, champion: championId, voice: ENEMY_VOICE, deck, enemies, mode, botSeed: seed + BOT_SEED_OFFSET,
  };
}

function exportEnemyTraces() {
  const enemyIds = Object.keys(ENEMIES);
  const count = enemyIds.length * ENEMY_PARTNERS.length;
  const scenarios = Array.from({ length: count }, (_, i) => runScenario(buildEnemyScenario(i, enemyIds)));
  writeFileSync(join(OUT_DIR, 'enemy-traces.json'), `${JSON.stringify({ source: 'roguelike-cartes/proto/src/engine', scenarios }, null, 1)}
`);
  const results = scenarios.reduce((acc, s) => ({ ...acc, [s.result]: (acc[s.result] ?? 0) + 1 }), {});
  console.log(`enemy : ${scenarios.length} scénarios, ${scenarios.reduce((n, s) => n + s.lines.length, 0)} lignes`, results);
}

/** Forme canonique d'une intention ; les valeurs absentes prennent le défaut du C#. */
function intentLine(i) {
  return `${i.kind}/${i.amount ?? 0}/${i.times ?? 1}/${i.brace ?? 0}/${i.to ?? '-'}/${i.all ? 1 : 0}`;
}

function enemyLine(e) {
  const loop = (e.loop ?? []).map(intentLine).join(';');
  return [e.id, e.name, e.voice, e.image ?? '-', e.sound ?? '-', e.callsAllies ? 1 : 0, e.callId ?? '-', e.evictionBelow ?? 0, e.boss ? 1 : 0, e.muffles ? 1 : 0, loop].join('|');
}

/** Définitions des ennemis, rencontres et libellés d'intention, comparés champ à champ par les tests C#. */
function exportEnemyDefs() {
  const intents = Object.values(ENEMIES).flatMap((e) => (e.loop ?? []).map((i) => `${e.id}:${intentLine(i)}=${intentText(i, i.amount ?? 0)}`));
  const defs = {
    source: 'roguelike-cartes/proto/src/engine/enemies.js',
    enemies: Object.values(ENEMIES).map(enemyLine),
    classic: CLASSIC_ENCOUNTERS.map((f) => f.join(',')),
    pools: ENCOUNTER_POOLS.map((p) => p.map((f) => f.join(',')).join('|')),
    intentTexts: intents,
  };
  writeFileSync(join(OUT_DIR, 'enemy-defs.json'), `${JSON.stringify(defs, null, 1)}
`);
  console.log(`enemy-defs : ${defs.enemies.length} ennemis, ${intents.length} intentions`);
}

function exportChampion(championId) {
  const scenarios = Array.from({ length: SCENARIO_COUNT }, (_, i) => runScenario(buildScenario(championId, i)));
  mkdirSync(OUT_DIR, { recursive: true });
  writeFileSync(join(OUT_DIR, `${championId}-traces.json`), `${JSON.stringify({ source: 'roguelike-cartes/proto/src/engine', scenarios }, null, 1)}\n`);
  const results = scenarios.reduce((acc, s) => ({ ...acc, [s.result]: (acc[s.result] ?? 0) + 1 }), {});
  console.log(`${championId} : ${scenarios.length} scénarios, ${scenarios.reduce((n, s) => n + s.lines.length, 0)} lignes`, results);
}

[...CHAMPION_IDS, ...BENCH_IDS].forEach(exportChampion);
exportEnemyTraces();
exportEnemyDefs();
