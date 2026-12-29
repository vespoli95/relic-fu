// Package a completely offline copy of the touch controller and a loopback-only
// PeerJS bridge. The game host can serve both without Node or a dev server.
import { build } from 'vite';
import { gzipSync } from 'node:zlib';
import { readFile, writeFile } from 'node:fs/promises';
const out = new URL('../../Assets/Resources/', import.meta.url);
const notices = [];
for (const pkg of ['peerjs', 'peerjs-js-binarypack', 'eventemitter3', '@msgpack/msgpack', 'webrtc-adapter', 'sdp',
  '@fontsource/grenze-gotisch', '@fontsource/alegreya']) {
  const file = pkg === 'webrtc-adapter' ? 'LICENSE.md' : 'LICENSE';
  const license = await readFile(new URL('../node_modules/' + pkg + '/' + file, import.meta.url), 'utf8');
  notices.push(pkg + '\n' + license.trim());
}
const credits = '<template id="third-party-notices">' + notices.join('\n\n').replaceAll('&', '&amp;').replaceAll('<', '&lt;') + '</template>';
for (const [name, input] of [['Controller','controller.html'], ['Bridge','scripts/unityBridge.js']]) {
  const { output } = await build({
    configFile: false, publicDir: false,
    build: { write: false, assetsInlineLimit: Number.MAX_SAFE_INTEGER, cssCodeSplit: false,
      rollupOptions: { input, output: { inlineDynamicImports: true } } },
  });
  const script = output.find(x => x.type === 'chunk').code;
  let css = output.find(x => x.fileName.endsWith('.css'))?.source ?? '';
  // An SVG also referenced as the document icon can be emitted separately.
  for (const asset of output.filter(x => x.fileName.endsWith('.svg'))) {
    const svg = Buffer.from(asset.source).toString('base64');
    css = css.replaceAll('/' + asset.fileName, 'data:image/svg+xml;base64,' + svg);
  }
  if (css.includes('/assets/')) throw Error('External URL in controller CSS');
  const page = name === 'Controller' ? await readFile(input,'utf8') :
    '<!doctype html><title>Relic Fu – online room</title><body><h1>Relic Fu</h1><p>Opening room…</p></body>';
  const html = page.replace(/<link rel="icon".*?>/, '<link rel="icon" href="data:,">')
    .replace(/<script.*?<\/script>/g, '')
    .replace('</body>', () => credits + '<style>'+css+'</style><script type="module">'+script+'</script></body>');
  await writeFile(new URL(name + '.bytes', out), gzipSync(html, { level: 9 }));
}
