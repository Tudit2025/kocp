// Offline, pinned meshoptimizer 1.3.0. Only topology changes; no vertex drift.
import {readFile, writeFile} from 'node:fs/promises';
import {MeshoptSimplifier} from './Vendor/meshoptimizer/meshopt_simplifier.mjs';
const [input, output] = process.argv.slice(2);
const data = JSON.parse(await readFile(input, 'utf8'));
await MeshoptSimplifier.ready;
const [indices, error] = MeshoptSimplifier.simplifyWithAttributes(
    new Uint32Array(data.faces), new Float32Array(data.positions), 3,
    new Float32Array(data.attributes), data.attributeWeights.length,
    data.attributeWeights, new Uint8Array(data.locked), data.target * 3,
    1, ['LockBorder', 'RegularizeLight']);
await writeFile(output, JSON.stringify({faces: Array.from(indices), error}));
