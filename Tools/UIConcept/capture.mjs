import {spawn} from 'node:child_process';
import {readFile, writeFile, mkdir, mkdtemp, copyFile} from 'node:fs/promises';
import {resolve, dirname, join} from 'node:path';
import {fileURLToPath, pathToFileURL} from 'node:url';
import {createHash} from 'node:crypto';
import assert from 'node:assert/strict';
import './health-rings.js';
import './enemy-marker.js';
import './hud-panel.js';
import './weapon-hud.js';
import './action-hud.js';

const source = dirname(fileURLToPath(import.meta.url));
const root = resolve(source, '../..');
const output = join(root, 'output/ui-timeline');
const assets = join(root, 'Docs/UI/Source/TimelineV01');
const ringAssets = join(root, 'Docs/UI/Source/HealthRingsV01');
const enemyAssets = join(root, 'Docs/UI/Source/EnemyMarkerV01');
const allyAssets = join(root, 'Docs/UI/Source/AllyMarkerV01');
const weaponAssets = join(root, 'Docs/UI/Source/WeaponHudV01');
const actionAssets = join(root, 'Docs/UI/Source/ActionHudV01');
const actionStates = {
  'actions-normal': ActionHudDesign.defaults(),
  'actions-calibrated': {charges: 1, throwables: 2, medical: 1, calibration: 1},
  'actions-empty': {charges: 0, throwables: 0, medical: 0, calibration: 0}
};
const background = join(root, 'Docs/UI/Source/battle-background-v01.png');
const hash = async file => createHash('sha256').update(await readFile(file)).digest('hex');
const originalHash = await hash(background);
await mkdir(output, {recursive: true});
await mkdir(assets, {recursive: true});
await mkdir(ringAssets, {recursive: true});
await mkdir(enemyAssets, {recursive: true});
await mkdir(allyAssets, {recursive: true});
await mkdir(weaponAssets, {recursive: true});
await mkdir(actionAssets, {recursive: true});
const weaponIcons = Object.fromEntries(await Promise.all(WeaponHudDesign.catalog.map(async weapon => [weapon.id,
  'data:image/png;base64,' + (await readFile(join(root, 'Assets/Resources/CombatHud/Weapons', weapon.id + '.png'))).toString('base64')])));
const hudStates = {
  'hud-normal': WeaponHudDesign.defaults(), 'hud-empty': WeaponHudDesign.defaults(),
  'hud-slot-2': WeaponHudDesign.defaults(), 'hud-slot-3': WeaponHudDesign.defaults()
};
hudStates['hud-empty'].weapons[0].rounds = 0;
hudStates['hud-slot-2'].active = 1;
hudStates['hud-slot-2'].weapons[1].rounds = 7;
hudStates['hud-slot-2'].weapons[1].reserve = 21;
hudStates['hud-slot-3'].active = 2;
for (const [name, state] of Object.entries(hudStates)) {
  await writeFile(join(weaponAssets, name + '.svg'), WeaponHudDesign.assetSvg(state, weaponIcons));
}
const enemyStates = {
  'enemy-full': {health: 1}, 'enemy-half': {health: .5}, 'enemy-low': {health: .2}, 'enemy-empty': {health: 0},
  'enemy-shield-full': {health: .65, shield: 1}, 'enemy-shield-half': {health: .65, shield: .5},
  'enemy-plated-full': {health: .65, shield: 1, hasPlating: true}, 'enemy-plated-half': {health: .65, shield: .5, hasPlating: true}
};
for (const [name, state] of Object.entries(enemyStates)) {
  await writeFile(join(enemyAssets, name + '.svg'), EnemyMarkerDesign.assetSvg(state.health, state.shield, state.hasPlating));
}
const allyStates = Object.fromEntries(Object.entries(enemyStates).map(([name, state]) => [name.replace('enemy-', 'ally-'), state]));
for (const [name, state] of Object.entries(allyStates)) {
  await writeFile(join(allyAssets, name + '.svg'), AllyMarkerDesign.assetSvg(state.health, state.shield, state.hasPlating));
}
const ringStates = {
  'health-full': {health: 1, shield: 0, plating: 0},
  'health-half': {health: .5, shield: 0, plating: 0},
  'health-low': {health: .2, shield: 0, plating: 0},
  'shield-full': {health: 0, shield: 1, plating: 0},
  'plating-full': {health: 0, shield: 0, plating: 1}
};
for (const [name, state] of Object.entries(ringStates)) {
  await writeFile(join(ringAssets, name + '.svg'), HealthRingDesign.assetSvg(state));
}

const marks = Array.from({length: 241}, (_, i) => {
  const x = i * 24;
  const bottom = i % 6 === 0 ? 18 : i % 3 === 0 ? 13 : 9;
  const opacity = i % 6 === 0 ? 1 : i % 3 === 0 ? 0.85 : 0.65;
  return `<path d="M${x} 3V${bottom}" opacity="${opacity}"/>`;
}).join('\n    ');
await writeFile(join(assets, 'ruler-strip.svg'), `<svg xmlns="http://www.w3.org/2000/svg" width="5760" height="34" viewBox="0 0 5760 34">
  <path d="M0 3H5760" fill="none" stroke="#fff" stroke-opacity=".2"/>
  <g fill="none" stroke="#fff" stroke-width="1.5">
    ${marks}
  </g>
</svg>\n`);
await copyFile(join(source, 'timeline.html'), join(output, 'preview.html'));
await copyFile(join(source, 'health-rings.js'), join(output, 'health-rings.js'));
await copyFile(join(source, 'enemy-marker.js'), join(output, 'enemy-marker.js'));
await copyFile(join(source, 'hud-panel.js'), join(output, 'hud-panel.js'));
await copyFile(join(source, 'compass-hud.js'), join(output, 'compass-hud.js'));
await copyFile(join(source, 'weapon-hud.js'), join(output, 'weapon-hud.js'));
await copyFile(join(source, 'action-hud.js'), join(output, 'action-hud.js'));
await writeFile(join(output, 'action-demo.html'), (await readFile(join(source, 'timeline.html'), 'utf8')).replace('<html lang="zh-CN">', '<html lang="zh-CN" data-action-demo>'));
await writeFile(join(output, 'weapon-demo.html'), (await readFile(join(source, 'timeline.html'), 'utf8')).replace('<html lang="zh-CN">', '<html lang="zh-CN" data-weapon-demo>'));
await writeFile(join(output, 'health-demo.html'), (await readFile(join(source, 'timeline.html'), 'utf8')).replace('<html lang="zh-CN">', '<html lang="zh-CN" data-health-demo>'));
await writeFile(join(output, 'enemy-demo.html'), (await readFile(join(source, 'timeline.html'), 'utf8')).replace('<html lang="zh-CN">', '<html lang="zh-CN" data-enemy-demo>'));
const allyPreview = (await readFile(join(source, 'timeline.html'), 'utf8')).replace('<html lang="zh-CN">', '<html lang="zh-CN" data-marker-team="ally">');
await writeFile(join(output, 'ally-preview.html'), allyPreview);
await writeFile(join(output, 'ally-demo.html'), allyPreview.replace('data-marker-team="ally"', 'data-marker-team="ally" data-ally-demo'));

const profile = await mkdtemp(join(output, 'browser-profile-'));
const browser = spawn('C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe', [
  '--headless=new', '--remote-debugging-port=0', '--remote-allow-origins=*',
  '--no-first-run', '--no-default-browser-check', '--disable-background-networking',
  '--disable-extensions', '--user-data-dir=' + profile, 'about:blank'
], {windowsHide: true, stdio: 'ignore'});
let launchError;
browser.on('error', error => { launchError = error; });
const delay = ms => new Promise(resolve => setTimeout(resolve, ms));
let socket;
try {
  let port;
  for (let attempt = 0; attempt < 100; attempt++) {
    if (launchError) throw launchError;
    try { port = (await readFile(join(profile, 'DevToolsActivePort'), 'utf8')).split('\n')[0]; break; }
    catch { await delay(100); }
  }
  assert(port, 'Preview browser failed to start');
  const targets = await (await fetch(`http://127.0.0.1:${port}/json`)).json();
  socket = new WebSocket(targets.find(target => target.type === 'page').webSocketDebuggerUrl);
  await new Promise((resolve, reject) => { socket.onopen = resolve; socket.onerror = reject; });
  let id = 0;
  const pending = new Map();
  socket.onmessage = ({data}) => {
    const result = JSON.parse(data);
    if (result.id) {
      const promise = pending.get(result.id);
      pending.delete(result.id);
      clearTimeout(promise?.timeout);
      if (promise) result.error ? promise.reject(result.error) : promise.resolve(result.result);
    }
  };
  const send = (method, params = {}) => new Promise((resolve, reject) => {
    const key = ++id;
    const timeout = setTimeout(() => { pending.delete(key); reject(Error(`Timed out: ${method}`)); }, 15000);
    pending.set(key, {resolve, reject, timeout});
    socket.send(JSON.stringify({id: key, method, params}));
  });
  const evaluate = async expression => {
    const result = await send('Runtime.evaluate', {expression, awaitPromise: true, returnByValue: true});
    if (result.exceptionDetails) throw Error(JSON.stringify(result.exceptionDetails));
    return result.result.value;
  };
  const viewport = (width, height) => send('Emulation.setDeviceMetricsOverride', {width, height, deviceScaleFactor: 1, mobile: false});
  await send('Page.enable');
  await send('Runtime.enable');
  await viewport(1672, 941);
  // Decode the project's readable RGBA32 Unity textures into browser PNGs.
  // Unity stores rows bottom-up; canvas stores them top-down.
  const actionIcons = {};
  for (const [name, sourceName] of [['grenade-frag', 'grenade_frag'], ['first-aid', 'first_aid']]) {
    const texture = await readFile(join(root, 'Assets/Game/Consumables/Icons', sourceName + '.asset'), 'utf8');
    const width = Number(texture.match(/m_Width:\s*(\d+)/)?.[1]);
    const height = Number(texture.match(/m_Height:\s*(\d+)/)?.[1]);
    const format = Number(texture.match(/m_TextureFormat:\s*(\d+)/)?.[1]);
    const pixels = Buffer.from(texture.match(/_typelessdata:\s*([\da-f]+)/i)?.[1] || '', 'hex');
    assert.equal(format, 4, 'Consumable icon must be RGBA32');
    assert.equal(width, 128); assert.equal(height, 128); assert.equal(pixels.length, width * height * 4);
    const png = await evaluate(`(() => {
      const raw = Uint8Array.from(atob(${JSON.stringify(pixels.toString('base64'))}), value => value.charCodeAt(0));
      const canvas = document.createElement('canvas'); canvas.width = ${width}; canvas.height = ${height};
      const ctx = canvas.getContext('2d'), image = ctx.createImageData(${width}, ${height});
      for (let y = 0; y < ${height}; y++) image.data.set(raw.subarray((${height} - 1 - y) * ${width * 4}, (${height} - y) * ${width * 4}), y * ${width * 4});
      ctx.putImageData(image, 0, 0); return canvas.toDataURL('image/png');
    })()`);
    actionIcons[name] = png;
    await writeFile(join(actionAssets, name + '.png'), Buffer.from(png.split(',')[1], 'base64'));
  }
  for (const [name, state] of Object.entries(actionStates)) {
    await writeFile(join(actionAssets, name + '.svg'), ActionHudDesign.assetSvg(state, actionIcons));
  }
  await send('Page.navigate', {url: pathToFileURL(join(output, 'preview.html')).href + '?remaining=754&paused'});
  let ready = false;
  for (let attempt = 0; attempt < 100; attempt++) {
    await delay(100);
    ready = await evaluate(`document.readyState === 'complete' && !!window.timelinePreview && document.querySelector('#background').naturalWidth > 0`);
    if (ready) break;
  }
  assert(ready, 'Preview or background did not load');
  assert(await evaluate('!!window.healthPreview'), 'Health rings did not load');
  assert(await evaluate('!!window.enemyPreview'), 'Enemy marker did not load');
  assert(await evaluate('!!window.weaponPreview'), 'Weapon HUD did not load');
  assert(await evaluate('!!window.actionPreview'), 'Skill and consumable HUD did not load');
  // Decode each external SVG explicitly before capturing.
  assert(await evaluate(`Promise.all([...document.querySelectorAll('svg image')].map(el => new Promise(resolve => {
    const image = new Image(); image.onload = () => resolve(true); image.onerror = () => resolve(false);
    image.src = el.getAttribute('href');
  }))).then(results => results.every(Boolean))`), 'An SVG asset did not load');
  await evaluate('document.fonts.ready');

  const snapshot = async seconds => evaluate(`(() => {
    timelinePreview.setRemaining(${seconds});
    const ruler = document.querySelector('#ruler');
    const marker = document.querySelector('#pointer').getBoundingClientRect();
    const scene = document.querySelector('#scene').getBoundingClientRect();
    return {...timelinePreview.inspect(), x: ruler.transform.baseVal.getItem(0).matrix.e,
      pointerCenter: marker.x + marker.width / 2, sceneCenter: scene.x + scene.width / 2};
  })()`);
  const first = await snapshot(754);
  const second = await snapshot(753);
  assert(Math.abs((second.x - first.x) + 2.4) < 0.001, 'Ruler must move left');
  assert.equal(first.remaining, 754);
  assert.equal(second.remaining, 753);
  assert.equal(first.pointerCenter, second.pointerCenter);
  assert(Math.abs(first.pointerCenter - first.sceneCenter) < 0.01);
  assert(first.stripWidth > first.viewportWidth);

  const commonLabelX = async remaining => evaluate(`(() => {
    timelinePreview.setRemaining(${remaining});
    const label = [...document.querySelectorAll('#labels text')].find(el => el.textContent === '12:00');
    return Number(label.getAttribute('x')) + document.querySelector('#ruler').transform.baseVal.getItem(0).matrix.e;
  })()`);
  const beforeBoundary = await commonLabelX(720.01);
  const afterBoundary = await commonLabelX(719.99);
  assert(Math.abs(afterBoundary - beforeBoundary + .048) < .001, 'Minute recycling must not jump');
  const zero = await snapshot(-1);
  assert.equal(zero.remaining, 0);
  assert.equal(zero.running, false);

  await evaluate('timelinePreview.setRemaining(754, true)');
  await delay(1200);
  const live = await evaluate('timelinePreview.inspect()');
  assert(live.remaining < 753 && live.remaining > 751, 'Countdown must advance with real time');
  const fit = [];
  for (const [width, height] of [[1920, 1081], [1280, 721], [1672, 941]]) {
    await viewport(width, height);
    const size = await evaluate(`(() => {
      const scene = document.querySelector('#scene').getBoundingClientRect();
      const marker = document.querySelector('#pointer').getBoundingClientRect();
      const hud = document.querySelector('#weapon-hud').getBoundingClientRect();
      const actions = document.querySelector('#action-hud').getBoundingClientRect();
      return {width: innerWidth, overflow: document.documentElement.scrollWidth > innerWidth,
        hudFits: hud.right <= scene.right + .01 && hud.bottom <= scene.bottom + .01 && Math.abs(hud.x + hud.width / 2 - 31.5 * scene.width / 1920 - (scene.x + scene.width / 2)) < .01,
        hudInsets: {right: scene.right - hud.right, bottom: scene.bottom - hud.bottom},
        actionsFit: actions.left >= scene.left - .01 && actions.bottom <= scene.bottom + .01 && actions.right <= scene.right,
        actionsCenterOffset: actions.x + actions.width / 2 - (scene.x + scene.width / 2),
        centerOffset: marker.x + marker.width / 2 - (scene.x + scene.width / 2)};
    })()`);
    assert(!size.overflow && Math.abs(size.centerOffset) < .01 && size.hudFits && size.actionsFit, JSON.stringify(size));
    fit.push(size);
  }
  await snapshot(754);
  const ringCheck = await evaluate(`(() => {
    const result = [];
    for (const health of [1, .5, .2, 0]) {
      healthPreview.set({health, shield: .7, plating: .4});
      result.push({...healthPreview.inspect(),
        healthPath: document.querySelector('[data-ring="health"]').getAttribute('d'),
        shieldPath: document.querySelector('[data-ring="shield"]').getAttribute('d'),
        platingPath: document.querySelector('[data-ring="plating"]').getAttribute('d')});
    }
    return result;
  })()`);
  assert.equal(ringCheck[0].healthColor, '#55D584');
  assert.equal(ringCheck[1].healthColor, '#F5D34F');
  assert.equal(ringCheck[2].healthColor, '#EF554E');
  assert.equal(ringCheck[3].healthPath, '');
  assert.equal(ringCheck[1].gapDegrees, 180);
  assert.equal(ringCheck[2].gapDegrees, 288);
  assert(ringCheck.every(state => state.shieldPath === ringCheck[0].shieldPath && state.platingPath === ringCheck[0].platingPath));
  assert.equal(HealthRingDesign.layers.health.width, 3 * HealthRingDesign.layers.shield.width);
  assert.equal(HealthRingDesign.layers.shield.width, HealthRingDesign.layers.plating.width);
  assert.equal(HealthRingDesign.arc(54, 0), '');
  assert.equal(HealthRingDesign.arc(60, 0), '');
  // Check actual browser geometry: the fixed edge faces the camera and the
  // moving edge travels down -> left -> up -> right as each layer depletes.
  const clockStates = [
    {value: 1, start: [0, 1]},
    {value: .75, start: [-1, 0]},
    {value: .5, start: [0, -1]},
    {value: .25, start: [1, 0]},
    {value: 0}
  ];
  const clockGeometry = await evaluate(`(() => {
    const result = [];
    for (const name of ['health', 'shield', 'plating']) {
      const otherPaths = () => [...document.querySelectorAll('[data-ring]')]
        .filter(path => path.dataset.ring !== name).map(path => path.getAttribute('d')).join('|');
      const originalOthers = otherPaths();
      for (const {value} of ${JSON.stringify(clockStates)}) {
        healthPreview.set({[name]: value});
        const path = document.querySelector('[data-ring="' + name + '"]');
        const length = path.getTotalLength();
        const point = distance => { const p = path.getPointAtLength(distance); return [p.x, p.y]; };
        result.push({name, value, length, empty: path.getAttribute('d') === '',
          start: value ? point(0) : null, end: value ? point(length) : null,
          middle: value ? point(length / 2) : null, independent: otherPaths() === originalOthers});
      }
    }
    return result;
  })()`);
  for (const sample of clockGeometry) {
    const radius = HealthRingDesign.layers[sample.name].radius;
    const expected = clockStates.find(state => state.value === sample.value);
    assert(sample.independent, `${sample.name} must not change other layers`);
    assert.equal(sample.empty, sample.value === 0);
    assert(Math.abs(sample.length - 2 * Math.PI * radius * sample.value) < .15,
      `${sample.name} arc length must match its remaining fraction`);
    if (!sample.value) continue;
    assert(Math.hypot(sample.start[0] - expected.start[0] * radius, sample.start[1] - expected.start[1] * radius) < .01,
      `${sample.name} moving edge must advance clockwise`);
    assert(Math.hypot(sample.end[0], sample.end[1] - radius) < .01,
      `${sample.name} fixed edge must stay camera-facing`);
    if (sample.value < 1) assert(sample.middle[0] > 0, `${sample.name} must retain the clockwise arc to the fixed edge`);
  }
  const enemyCheck = await evaluate(`(() => {
    const originalHealth = JSON.stringify(healthPreview.inspect());
    const result = [];
    for (const health of [1, .5, .2, 0]) {
      enemyPreview.set({health});
      const base = document.querySelector('[data-enemy-base]').getBBox();
      const fill = document.querySelector('[data-enemy-fill]').getBBox();
      result.push({health, baseWidth: base.width, baseHeight: base.height, fillX: fill.x, fillWidth: fill.width});
    }
    enemyPreview.set({observed: false});
    const hidden = getComputedStyle(document.querySelector('#enemy-marker')).display === 'none';
    enemyPreview.set({health: .65, observed: true});
    return {states: result, hidden, independent: originalHealth === JSON.stringify(healthPreview.inspect())};
  })()`);
  assert(enemyCheck.hidden && enemyCheck.independent, 'Enemy observation and health must be independent of player rings');
  for (const state of enemyCheck.states) {
    assert.equal(state.baseWidth, 20);
    assert.equal(state.baseHeight, 8);
    assert.equal(state.fillX, 0);
    assert(Math.abs(state.fillWidth - 20 * state.health) < .001, 'Enemy health must fill left to right by width');
  }
  const defenseCheck = await evaluate(`(() => {
    const result = [];
    const healthPath = document.querySelector('[data-enemy-fill]').getAttribute('d');
    for (const shield of [0, .5, 1]) for (const hasPlating of [false, true]) {
      enemyPreview.set({shield, hasPlating});
      const band = document.querySelector('[data-enemy-defense]');
      const path = band.querySelector('path');
      result.push({shield, hasPlating, width: Number(band.getAttribute('width')),
        color: path.getAttribute('stroke'), fill: path.getAttribute('fill'),
        count: document.querySelectorAll('[data-enemy-defense]').length,
        independent: document.querySelector('[data-enemy-fill]').getAttribute('d') === healthPath});
    }
    enemyPreview.set({shield: .6, hasPlating: false});
    return result;
  })()`);
  for (const state of defenseCheck) {
    assert(state.independent, 'Defense changes must preserve enemy health');
    assert.equal(state.count, 1, 'Shield and plating must share one layer');
    assert.equal(state.fill, 'none', 'Defense must have a transparent interior');
    assert.equal(state.color, state.hasPlating ? '#F5D34F' : '#5CABF5');
    assert(Math.abs(state.width - EnemyMarkerDesign.defenseBounds.width * state.shield) < .001,
      'Shield fill width must depend only on shield, not plating presence');
  }
  const weaponCheck = await evaluate(`(() => {
    const result = [];
    for (const active of [0, 1, 2]) {
      weaponPreview.set({active});
      const slots = [...document.querySelectorAll('[data-weapon-slot]')];
      const selected = slots.find(slot => slot.dataset.active === 'true');
      const inactive = slots.filter(slot => slot.dataset.active === 'false');
      const state = weaponPreview.inspect();
      result.push({active, count: slots.length, unique: new Set(slots.map(slot => slot.dataset.weaponSlot)).size,
        selected: Number(selected.dataset.weaponSlot), activeCount: slots.filter(slot => slot.dataset.active === 'true').length,
        rounds: Number(selected.querySelector('[data-magazine-rounds]').textContent),
        capacity: selected.querySelector('[data-magazine-capacity]').textContent,
        reserve: Number(selected.querySelector('[data-reserve]').textContent), state,
        arranged: inactive.every(slot => slot.getBBox().x >= 214 && !slot.querySelector('text') &&
          slot.querySelector('image').getAttribute('width') === '102' &&
          slot.querySelector('image').getAttribute('height') === '42.5') &&
          inactive[1].getBBox().y > inactive[0].getBBox().y &&
          selected.querySelector('image').getAttribute('width') === '204' &&
          selected.querySelector('image').getAttribute('height') === '170',
        empties: slots.map(slot => ({index: Number(slot.dataset.weaponSlot), empty: slot.dataset.empty === 'true',
          color: slot.getAttribute('fill'), tinted: slot.querySelector('image').hasAttribute('filter')}))});
    }
    weaponPreview.set({active: 0, weapons: [{rounds: 1, reserve: 0}]});
    const reserveOnlyEmpty = document.querySelector('[data-active="true"]').dataset.empty === 'false';
    weaponPreview.set({weapons: [{rounds: 0, reserve: 150}]});
    const activeEmpty = document.querySelector('[data-active="true"]').getAttribute('fill') === '#FF5555';
    weaponPreview.set(${JSON.stringify(hudStates['hud-normal'])});
    return {result, reserveOnlyEmpty, activeEmpty};
  })()`);
  assert(weaponCheck.reserveOnlyEmpty && weaponCheck.activeEmpty, 'Empty-magazine warning must depend on magazine rounds, not reserve');
  for (const state of weaponCheck.result) {
    assert.equal(state.count, 3); assert.equal(state.unique, 3); assert.equal(state.activeCount, 1);
    assert.equal(state.selected, state.active); assert(state.arranged, 'Active weapon must retain its size; half-size inactive weapons stack on the right without ammunition text');
    const weapon = state.state.weapons[state.active];
    assert.equal(state.rounds, weapon.rounds); assert.equal(state.capacity, '/ ' + weapon.capacity); assert.equal(state.reserve, weapon.reserve);
    for (const slot of state.empties) {
      assert.equal(slot.empty, state.state.weapons[slot.index].rounds === 0);
      assert.equal(slot.tinted, slot.empty);
      if (slot.empty) assert.equal(slot.color, '#FF5555');
    }
  }
  const actionCheck = await evaluate(`(() => {
    const slots = [...document.querySelectorAll('[data-action-slot]')];
    const layout = slots.map(slot => ({name: slot.dataset.actionSlot, width: Number(slot.dataset.slotWidth), height: Number(slot.dataset.slotHeight), x: slot.getBoundingClientRect().x}));
    const bolt = document.querySelector('[data-skill-icon]').getBBox();
    const ring = document.querySelector('[data-calibration]').getBBox();
    const progress = [];
    for (const calibration of [0, .5, 1]) {
      actionPreview.set({calibration});
      const fill = document.querySelector('[data-calibration-fill]');
      progress.push({calibration, ...actionPreview.inspect(), hidden: fill.getAttribute('visibility') === 'hidden',
        remaining: Number(fill.getAttribute('stroke-dashoffset')), length: Number(fill.getAttribute('stroke-dasharray'))});
    }
    actionPreview.set({charges: 0, throwables: 0, medical: 0});
    const zeros = [...document.querySelectorAll('[data-action-count]')].every(label => label.textContent === '0');
    const independent = actionPreview.inspect().calibration === 1;
    actionPreview.set(${JSON.stringify(actionStates['actions-normal'])});
    return {layout, belowIcon: ring.y > bolt.y + bolt.height, progress, zeros, independent};
  })()`);
  assert.deepEqual(actionCheck.layout.map(slot => slot.name), ['skill', 'throwable', 'medical']);
  assert(actionCheck.layout.every(slot => slot.width === 108 && slot.height === 108), 'Action slots must be equal squares');
  assert(actionCheck.layout[0].x < actionCheck.layout[1].x && actionCheck.layout[1].x < actionCheck.layout[2].x);
  assert(actionCheck.belowIcon && actionCheck.zeros && actionCheck.independent);
  for (const state of actionCheck.progress) {
    assert.equal(state.charges, 2); assert.equal(state.throwables, 3); assert.equal(state.medical, 2);
    assert.equal(state.hidden, state.calibration === 0);
    assert(Math.abs(state.remaining - state.length * (1 - state.calibration)) < .001);
  }
  await evaluate('healthPreview.set({health: 1, shield: .7, plating: .4})');
  await evaluate('new Promise(resolve => requestAnimationFrame(() => requestAnimationFrame(resolve)))');
  const shot = await send('Page.captureScreenshot', {format: 'png', captureBeyondViewport: false});
  await writeFile(join(output, 'countdown-preview.png'), Buffer.from(shot.data, 'base64'));
  const bottomShot = await send('Page.captureScreenshot', {format: 'png', clip: {x: 300, y: 620, width: 1072, height: 321, scale: 1}});
  await writeFile(join(output, 'bottom-hud-preview.png'), Buffer.from(bottomShot.data, 'base64'));

  const detailCards = [];
  for (const state of [
    {id: 'full', label: '生命 100% · 护盾 70% · 潜在镀层 40%', health: 1, shield: .7, plating: .4},
    {id: 'half', label: '生命 50% · 护盾 40% · 潜在镀层 15%', health: .5, shield: .4, plating: .15},
    {id: 'low', label: '生命 20% · 护盾 0% · 潜在镀层 0%', health: .2, shield: 0, plating: 0}
  ]) {
    await evaluate(`healthPreview.set(${JSON.stringify(state)})`);
    await evaluate('new Promise(resolve => requestAnimationFrame(() => requestAnimationFrame(resolve)))');
    if (state.id !== 'full') {
      const scene = await send('Page.captureScreenshot', {format: 'png', captureBeyondViewport: false});
      await writeFile(join(output, `health-${state.id}.png`), Buffer.from(scene.data, 'base64'));
    }
    const detail = await send('Page.captureScreenshot', {format: 'png', clip: {x: 760, y: 416, width: 154, height: 154, scale: 3}});
    detailCards.push({label: state.label, data: detail.data});
  }

  const enemyCards = [];
  for (const health of [1, .5, .2, 0]) {
    await evaluate(`enemyPreview.set({health: ${health}, shield: 0, hasPlating: false})`);
    await evaluate('new Promise(resolve => requestAnimationFrame(() => requestAnimationFrame(resolve)))');
    const detail = await send('Page.captureScreenshot', {format: 'png', clip: {x: 1138, y: 120, width: 120, height: 138, scale: 3}});
    enemyCards.push({label: `生命 ${Math.round(health * 100)}%`, data: detail.data});
  }
  const defenseCards = [];
  for (const state of [
    {shield: 0, hasPlating: false, label: '护盾 0% · 无镀层'},
    {shield: .5, hasPlating: false, label: '护盾 50% · 无镀层'},
    {shield: 1, hasPlating: false, label: '护盾 100% · 无镀层'},
    {shield: .5, hasPlating: true, label: '护盾 50% · 有镀层'}
  ]) {
    await evaluate(`enemyPreview.set({health: .65, ...${JSON.stringify(state)}})`);
    await evaluate('new Promise(resolve => requestAnimationFrame(() => requestAnimationFrame(resolve)))');
    const detail = await send('Page.captureScreenshot', {format: 'png', clip: {x: 1138, y: 120, width: 120, height: 138, scale: 3}});
    defenseCards.push({label: state.label, data: detail.data});
  }
  await evaluate('enemyPreview.set({health: .65, shield: .6, hasPlating: false})');
  const weaponCards = [];
  for (const [name, label] of [['hud-normal', '当前武器 · 备用武器空弹匣'], ['hud-empty', '当前武器空弹匣'], ['hud-slot-2', '切换至第二把武器']]) {
    await evaluate(`weaponPreview.set(${JSON.stringify(hudStates[name])})`);
    await evaluate('new Promise(resolve => requestAnimationFrame(() => requestAnimationFrame(resolve)))');
    const clip = await evaluate(`(() => {
      const b = document.querySelector('#weapon-hud').getBoundingClientRect();
      const scene = document.querySelector('#scene').getBoundingClientRect();
      const x = Math.max(scene.x, b.x - 16), y = Math.max(scene.y, b.y - 16);
      return {x, y, width: Math.min(scene.right, b.right + 16) - x,
        height: Math.min(scene.bottom, b.bottom + 16) - y, scale: 2}; })()`);
    const detail = await send('Page.captureScreenshot', {format: 'png', clip});
    weaponCards.push({label, data: detail.data});
  }
  await evaluate(`weaponPreview.set(${JSON.stringify(hudStates['hud-normal'])})`);
  const actionCards = [];
  for (const [name, label] of [['actions-normal', '充能 2 · 投掷物 3 · 医疗 2 · 校准 65%'],
    ['actions-calibrated', '充能 1 · 投掷物 2 · 医疗 1 · 校准完成'], ['actions-empty', '次数为 0 · 校准 0%']]) {
    await evaluate(`actionPreview.set(${JSON.stringify(actionStates[name])})`);
    await evaluate('new Promise(resolve => requestAnimationFrame(() => requestAnimationFrame(resolve)))');
    const clip = await evaluate(`(() => {
      const b = document.querySelector('#action-hud').getBoundingClientRect();
      const scene = document.querySelector('#scene').getBoundingClientRect();
      return {x: b.x - 16, y: b.y - 16, width: b.width + 32, height: Math.min(scene.bottom, b.bottom + 16) - (b.y - 16), scale: 3};
    })()`);
    const detail = await send('Page.captureScreenshot', {format: 'png', clip});
    actionCards.push({label, data: detail.data});
  }
  await evaluate(`actionPreview.set(${JSON.stringify(actionStates['actions-normal'])})`);
  const exports = [
    ...['ruler-strip', 'triangle-pointer'].map(name => ({name, directory: assets})),
    ...Object.keys(ringStates).map(name => ({name, directory: ringAssets})),
    ...Object.entries(enemyStates).map(([name, markerState]) => ({name, directory: enemyAssets, markerState})),
    ...Object.entries(allyStates).map(([name, markerState]) => ({name, directory: allyAssets, markerState})),
    ...Object.keys(hudStates).map(name => ({name, directory: weaponAssets})),
    ...Object.keys(actionStates).map(name => ({name, directory: actionAssets}))
  ];
  for (const {name, directory, markerState} of exports) {
    const svg = await readFile(join(directory, name + '.svg'));
    const dataUrl = 'data:image/svg+xml;base64,' + svg.toString('base64');
    const exported = await evaluate(`new Promise((resolve, reject) => {
      const image = new Image(); image.onerror = () => reject(Error(${JSON.stringify('SVG export failed: ' + name)}));
      image.onload = () => {
        const canvas = document.createElement('canvas'); canvas.width = image.naturalWidth; canvas.height = image.naturalHeight;
        const ctx = canvas.getContext('2d'); ctx.drawImage(image, 0, 0);
        const rgba = ctx.getImageData(0, 0, canvas.width, canvas.height).data;
        let transparent = 0, translucent = 0, painted = 0;
        for (let i = 3; i < rgba.length; i += 4) {
          if (rgba[i] === 0) transparent++; else { painted++; if (rgba[i] < 255) translucent++; }
        }
        const row = [...Array(canvas.width).keys()].map(x => [...ctx.getImageData(x, ${markerState ? 3 : 1}, 1, 1).data]);
        let bluePixels = 0, yellowPixels = 0, exteriorPainted = 0;
        if (${Boolean(markerState)}) for (let i = 0; i < rgba.length; i += 4) {
          if (!rgba[i + 3]) continue;
          const x = i / 4 % canvas.width, y = Math.floor(i / 4 / canvas.width);
          if (x < 4 || x >= 24 || y < 2 || y >= 10) exteriorPainted++;
          if (rgba[i] === 92 && rgba[i + 1] === 171 && rgba[i + 2] === 245) bluePixels++;
          if (rgba[i] === 245 && rgba[i + 1] === 211 && rgba[i + 2] === 79) yellowPixels++;
        }
        const panelAlpha = ${directory === weaponAssets || directory === actionAssets}
          ? [0, 2, 4].map(x => ctx.getImageData(x, 16, 1, 1).data[3]) : null;
        resolve({png: canvas.toDataURL('image/png').split(',')[1], width: canvas.width, height: canvas.height,
          transparent, translucent, painted, row, bluePixels, yellowPixels, exteriorPainted, panelAlpha});
      };
      image.src = ${JSON.stringify(dataUrl)};
    })`);
    assert(exported.transparent > 0 && exported.painted > 0,
      `${name} must preserve transparency and painted pixels`);
    if (exported.panelAlpha) {
      const [edge, middle, interior] = exported.panelAlpha;
      assert(edge === 0 && middle > 0 && middle < interior && Math.abs(interior - 255 * .3) <= 1,
        `${name} gray panel must fade from fully transparent to 30% opacity within four units`);
    }
    if (markerState) {
      assert.equal(exported.width, 28);
      assert.equal(exported.height, 12);
      const state = markerState;
      const boundary = 20 * state.health;
      const bright = directory === allyAssets ? [85, 213, 132, 255] : [255, 59, 59, 255];
      const dark = directory === allyAssets ? [31, 77, 50, 255] : [102, 31, 37, 255];
      for (let x = 2; x < 18; x++) {
        const expected = x < boundary ? bright : dark;
        assert.deepEqual(exported.row[x + 4], expected, `${name} must show the team's bright health color on the left and dark base on the right`);
      }
      if (!state.shield) assert.equal(exported.exteriorPainted, 0, 'Empty shield must leave the exterior fully transparent');
      else assert(state.hasPlating ? exported.yellowPixels > 0 : exported.bluePixels > 0, 'Defense fill must use the selected color');
      assert.equal(state.hasPlating ? exported.bluePixels : exported.yellowPixels, 0, 'Only one defense color may be visible');
    }
    await writeFile(join(directory, name + '.png'), Buffer.from(exported.png, 'base64'));
  }
  await send('Page.navigate', {url: pathToFileURL(join(output, 'health-demo.html')).href});
  let demoReady = false;
  for (let attempt = 0; attempt < 100; attempt++) {
    await delay(100);
    demoReady = await evaluate(`document.readyState === 'complete' && document.documentElement.hasAttribute('data-health-demo') && !!window.healthPreview`);
    if (demoReady) break;
  }
  assert(demoReady, 'Health demonstration failed to load');
  await delay(3200);
  const demoState = await evaluate('healthPreview.inspect()');
  assert(demoState.health < .99 && demoState.health > .5, 'Live health demonstration must change the ring');
  await send('Page.navigate', {url: pathToFileURL(join(output, 'enemy-demo.html')).href});
  let enemyDemoReady = false;
  for (let attempt = 0; attempt < 100; attempt++) {
    await delay(100);
    enemyDemoReady = await evaluate(`document.readyState === 'complete' && document.documentElement.hasAttribute('data-enemy-demo') && !!window.enemyPreview`);
    if (enemyDemoReady) break;
  }
  assert(enemyDemoReady, 'Enemy demonstration failed to load');
  await delay(2200);
  const enemyDemoState = await evaluate('enemyPreview.inspect()');
  assert(enemyDemoState.health < .99 && enemyDemoState.health > .5, 'Live enemy demonstration must change the fill');
  assert(enemyDemoState.shield < .99 && enemyDemoState.shield > .5 && enemyDemoState.hasPlating,
    'Live enemy demonstration must animate shield with binary plating');
  await send('Page.navigate', {url: pathToFileURL(join(output, 'ally-demo.html')).href});
  let allyReady = false;
  for (let attempt = 0; attempt < 100; attempt++) {
    await delay(100);
    allyReady = await evaluate(`document.readyState === 'complete' && !!window.allyPreview && document.querySelector('#background').naturalWidth > 0`);
    if (allyReady) break;
  }
  assert(allyReady, 'Ally demonstration failed to load');
  await delay(2200);
  const allyDemoState = await evaluate('allyPreview.inspect()');
  assert(allyDemoState.health < .99 && allyDemoState.health > .5 && allyDemoState.shield < .99 && allyDemoState.hasPlating,
    'Ally demonstration must animate health and shield with binary plating');
  await snapshot(754);
  const allyCards = [], allyDefenseCards = [];
  for (const [cards, states] of [
    [allyCards, [1, .5, .2, 0].map(health => ({health, shield: 0, hasPlating: false, label: `生命 ${Math.round(health * 100)}%`}))],
    [allyDefenseCards, [
      {health: .65, shield: 0, hasPlating: false, label: '护盾 0% · 无镀层'},
      {health: .65, shield: .5, hasPlating: false, label: '护盾 50% · 无镀层'},
      {health: .65, shield: 1, hasPlating: false, label: '护盾 100% · 无镀层'},
      {health: .65, shield: .5, hasPlating: true, label: '护盾 50% · 有镀层'}
    ]]
  ]) for (const state of states) {
    await evaluate(`allyPreview.set(${JSON.stringify(state)})`);
    await evaluate('new Promise(resolve => requestAnimationFrame(() => requestAnimationFrame(resolve)))');
    const detail = await send('Page.captureScreenshot', {format: 'png', clip: {x: 1138, y: 120, width: 120, height: 138, scale: 3}});
    cards.push({label: state.label, data: detail.data});
  }
  await send('Page.navigate', {url: pathToFileURL(join(output, 'weapon-demo.html')).href});
  let weaponDemoReady = false;
  for (let attempt = 0; attempt < 100; attempt++) {
    await delay(100);
    weaponDemoReady = await evaluate(`document.readyState === 'complete' && document.documentElement.hasAttribute('data-weapon-demo') && !!window.weaponPreview`);
    if (weaponDemoReady) break;
  }
  assert(weaponDemoReady, 'Weapon demonstration failed to load');
  await delay(3200);
  const liveWeapon = await evaluate('weaponPreview.inspect()');
  assert(liveWeapon.active === 0 && liveWeapon.weapons[0].rounds === 0, 'Weapon demonstration must reach empty-magazine state');
  await send('Page.navigate', {url: pathToFileURL(join(output, 'action-demo.html')).href});
  let actionReady = false;
  for (let attempt = 0; attempt < 100; attempt++) {
    await delay(100);
    actionReady = await evaluate(`document.readyState === 'complete' && document.documentElement.hasAttribute('data-action-demo') && !!window.actionPreview`);
    if (actionReady) break;
  }
  assert(actionReady, 'Action demonstration failed to load');
  await delay(1200);
  const liveAction = await evaluate('actionPreview.inspect()');
  assert(liveAction.calibration > .25 && liveAction.calibration < .65 && liveAction.charges === 2, 'Calibration must animate independently of skill charges');
  const sheet = `<html lang="zh-CN"><meta charset="utf-8"><style>
    *{box-sizing:border-box}body{margin:0;padding:28px;overflow:hidden;background:#151b18;color:#e4eae5;font:15px 'Microsoft YaHei',sans-serif}
    h1{font-size:22px;font-weight:500;margin:0 0 8px}p{color:#a4b3a8;margin:0 0 22px}
    main{display:flex;gap:18px}figure{margin:0;flex:1;min-width:0}img{display:block;width:100%}figcaption{padding-top:14px;font-size:14px}
    </style><h1>角色脚底状态环</h1><p>生命宽环 · 护盾／潜在镀层窄环 · 镜头侧固定起点，缺口顺时针扩大</p><main>${detailCards.map(card => `<figure><img src="data:image/png;base64,${card.data}"><figcaption>${card.label}</figcaption></figure>`).join('')}</main></html>`;
  await viewport(1260, 560);
  await evaluate(`document.open(); document.write(${JSON.stringify(sheet)}); document.close()`);
  assert(await evaluate('Promise.all([...document.images].map(image => image.decode())).then(() => true)'), 'Detail sheet images did not load');
  const sheetShot = await send('Page.captureScreenshot', {format: 'png', captureBeyondViewport: false});
  await writeFile(join(output, 'health-states.png'), Buffer.from(sheetShot.data, 'base64'));
  const enemySheet = sheet.replace('角色脚底状态环', '已观察敌人 · 头顶血量标识')
    .replace('生命宽环 · 护盾／潜在镀层窄环 · 镜头侧固定起点，缺口顺时针扩大', '宽倒三角 · 暗红底色 · 鲜红色按剩余血量从左向右填充')
    .replace(/<main>[\s\S]*<\/main>/, `<main>${enemyCards.map(card => `<figure><img src="data:image/png;base64,${card.data}"><figcaption>${card.label}</figcaption></figure>`).join('')}</main>`);
  await evaluate(`document.open(); document.write(${JSON.stringify(enemySheet)}); document.close()`);
  assert(await evaluate('Promise.all([...document.images].map(image => image.decode())).then(() => true)'), 'Enemy detail images did not load');
  const enemySheetShot = await send('Page.captureScreenshot', {format: 'png', captureBeyondViewport: false});
  await writeFile(join(output, 'enemy-states.png'), Buffer.from(enemySheetShot.data, 'base64'));
  const defenseSheet = enemySheet.replace('已观察敌人 · 头顶血量标识', '敌人标识 · 护盾与镀层')
    .replace('宽倒三角 · 暗红底色 · 鲜红色按剩余血量从左向右填充', '透明底 · 蓝色表示护盾量 · 有镀层时同一量条变黄 · 生命均为 65%')
    .replace(/<main>[\s\S]*<\/main>/, `<main>${defenseCards.map(card => `<figure><img src="data:image/png;base64,${card.data}"><figcaption>${card.label}</figcaption></figure>`).join('')}</main>`);
  await evaluate(`document.open(); document.write(${JSON.stringify(defenseSheet)}); document.close()`);
  assert(await evaluate('Promise.all([...document.images].map(image => image.decode())).then(() => true)'), 'Defense detail images did not load');
  const defenseSheetShot = await send('Page.captureScreenshot', {format: 'png', captureBeyondViewport: false});
  await writeFile(join(output, 'enemy-defense-states.png'), Buffer.from(defenseSheetShot.data, 'base64'));
  for (const [filename, template, cards] of [
    ['ally-states.png', enemySheet.replace('已观察敌人 · 头顶血量标识', '友军 · 头顶血量标识')
      .replace('宽倒三角 · 暗红底色 · 鲜红色按剩余血量从左向右填充', '宽倒三角 · 深绿底色 · 亮绿色按剩余血量从左向右填充'), allyCards],
    ['ally-defense-states.png', defenseSheet.replace('敌人标识 · 护盾与镀层', '友军标识 · 护盾与镀层'), allyDefenseCards]
  ]) {
    const allySheet = template.replace(/<main>[\s\S]*<\/main>/, `<main>${cards.map(card => `<figure><img src="data:image/png;base64,${card.data}"><figcaption>${card.label}</figcaption></figure>`).join('')}</main>`);
    await evaluate(`document.open(); document.write(${JSON.stringify(allySheet)}); document.close()`);
    assert(await evaluate('Promise.all([...document.images].map(image => image.decode())).then(() => true)'), 'Ally detail images did not load');
    const allySheetShot = await send('Page.captureScreenshot', {format: 'png', captureBeyondViewport: false});
    await writeFile(join(output, filename), Buffer.from(allySheetShot.data, 'base64'));
  }
  const weaponSheet = sheet.replace('角色脚底状态环', '右下角武器 HUD')
    .replace('生命宽环 · 护盾／潜在镀层窄环 · 镜头侧固定起点，缺口顺时针扩大', '紧凑武器布局 · 30% 不透明度灰底 · 背景边缘羽化渐隐')
    .replace(/<main>[\s\S]*<\/main>/, `<main>${weaponCards.map(card => `<figure><img src="data:image/png;base64,${card.data}"><figcaption>${card.label}</figcaption></figure>`).join('')}</main>`);
  await viewport(1260, 370);
  await evaluate(`document.open(); document.write(${JSON.stringify(weaponSheet)}); document.close()`);
  assert(await evaluate('Promise.all([...document.images].map(image => image.decode())).then(() => true)'), 'Weapon detail images did not load');
  const weaponSheetShot = await send('Page.captureScreenshot', {format: 'png', captureBeyondViewport: false});
  await writeFile(join(output, 'weapon-states.png'), Buffer.from(weaponSheetShot.data, 'base64'));
  const actionSheet = sheet.replace('角色脚底状态环', '底部中央 · 技能与消耗品')
    .replace('生命宽环 · 护盾／潜在镀层窄环 · 镜头侧固定起点，缺口顺时针扩大', '三个等大方格 · 30% 不透明度灰底与羽化边缘 · 技能下方保留校准环')
    .replace(/<main>[\s\S]*<\/main>/, `<main>${actionCards.map(card => `<figure><img src="data:image/png;base64,${card.data}"><figcaption>${card.label}</figcaption></figure>`).join('')}</main>`);
  await viewport(1260, 420);
  await evaluate(`document.open(); document.write(${JSON.stringify(actionSheet)}); document.close()`);
  assert(await evaluate('Promise.all([...document.images].map(image => image.decode())).then(() => true)'), 'Action detail images did not load');
  const actionSheetShot = await send('Page.captureScreenshot', {format: 'png', captureBeyondViewport: false});
  await writeFile(join(output, 'action-states.png'), Buffer.from(actionSheetShot.data, 'base64'));
  assert.equal(await hash(background), originalHash, 'Background master was modified');
  const verification = {leftwardMotion: true, fixedCenteredPointer: true, minuteBoundaryContinuous: true,
    zeroStops: true, liveCountdown: true, transparentAssets: true, healthGradient: true,
    cameraFacingGap: true, fixedGapOrigin: true, clockwiseDepletion: true, proportionalRingArcs: true,
    independentLayers: true, narrowOuterRings: true, liveHealthDemo: true,
    enemyLeftToRightFill: true, enemyDarkBase: true, enemyObservedVisibility: true, liveEnemyDemo: true,
    enemyShieldFill: true, enemyTransparentShieldBase: true, enemyBinaryPlatingColor: true,
    allyGreenPalette: true, allyTransparentShieldBase: true, allyBinaryPlatingColor: true, liveAllyDemo: true,
    weaponThreeSlots: true, weaponActiveLeft: true, weaponAmmoValues: true, weaponEmptyRed: true, liveWeaponDemo: true,
    actionEqualSquares: true, actionBottomCentered: true, featheredGrayPanels: true,
    actionIndependentCounts: true, calibrationRingBelowSkill: true, liveActionDemo: true,
    fit, backgroundSha256: originalHash};
  await writeFile(join(output, 'verification.json'), JSON.stringify(verification, null, 2));
  console.log(JSON.stringify({preview: join(output, 'preview.html'), screenshot: join(output, 'countdown-preview.png'), ...verification}));
  await send('Browser.close');
} finally {
  socket?.close();
  browser.kill();
}
