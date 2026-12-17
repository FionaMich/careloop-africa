// Serves the exported patient app (apps/mobile/dist) and proxies /patient-api to the gateway on one origin, so a browser can run the
// app against the local stack without CORS. Demo and screenshots only. Usage: node scripts/serve-app.mjs [port]
import { createServer, request } from 'node:http';
import { createReadStream, existsSync, statSync } from 'node:fs';
import { join, extname } from 'node:path';

const root = new URL('../apps/mobile/dist/', import.meta.url).pathname;
const gateway = new URL(process.env.GATEWAY ?? 'http://localhost:8080');
const types = { '.html': 'text/html', '.js': 'text/javascript', '.css': 'text/css', '.json': 'application/json', '.png': 'image/png', '.ttf': 'font/ttf', '.ico': 'image/x-icon', '.svg': 'image/svg+xml' };

createServer((req, res) => {
  if (req.url.startsWith('/patient-api/') || req.url.startsWith('/messaging/')) {
    const up = request({ host: gateway.hostname, port: gateway.port, path: req.url, method: req.method, headers: { ...req.headers, host: gateway.host } }, (r) => { res.writeHead(r.statusCode, r.headers); r.pipe(res); });
    up.on('error', () => { res.writeHead(502); res.end(); });
    return req.pipe(up);
  }
  let path = join(root, decodeURIComponent(req.url.split('?')[0]));
  if (!path.startsWith(root)) { res.writeHead(403); return res.end(); }
  if (existsSync(path) && statSync(path).isDirectory()) path = join(path, 'index.html');
  if (!existsSync(path)) path = existsSync(path + '.html') ? path + '.html' : join(root, 'index.html');
  res.writeHead(200, { 'content-type': types[extname(path)] ?? 'application/octet-stream' });
  createReadStream(path).pipe(res);
}).listen(Number(process.argv[2] ?? 8100), () => console.log(`app on http://localhost:${process.argv[2] ?? 8100}`));
