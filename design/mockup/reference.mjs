// Writes frames of the mockup for the test that compares them with the program's own frames
import fs from 'node:fs'; import zlib from 'node:zlib'; const rd = n => fs.readFileSync(new URL('./src/' + n, import.meta.url), 'utf8');
const E = new Function(rd('engine.js'))(), F = new Function('E', rd('flowscenes.js'))(E), out = [];
const add = (name, s, o) => { let f; for (let i = 0; i < 12; i++) f = s.draw(3 + i / 12, o); out.push({ name, w: f.w, h: f.h, rgba: zlib.deflateSync(Buffer.from(f.d.buffer)).toString('base64') }); };
add('leg0', F.panorama(300, 190, 0), { pos: .5, ghost: .83, boost: 0 }); add('leg0-goal', F.panorama(240, 160, 0), { pos: .05, ghost: 1, boost: .6 }); add('leg1', F.panorama(300, 190, 1), { pos: .3, ghost: .4, boost: 0 });
add('fly', F.strip(46, 36), { mode: 'fly' }); add('pause', F.strip(46, 36), { mode: 'pause' }); add('trouble', F.strip(198, 33), { mode: 'warn' });
fs.writeFileSync(new URL('../../tests/FocusRocket.Tests/mockup-frames.json', import.meta.url), JSON.stringify(out)); console.log(out.map(o => o.name).join(', '));
