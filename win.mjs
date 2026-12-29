// Windows'ta Node'un tek başına yapamadığı işler: npm bağımlılığı yerine Windows'la gelen PowerShell, win/yardimci.cs dosyasını derleyip çalıştırır.
import { spawn } from 'node:child_process';
import path, { duz } from './yol.mjs';

// Tam yol verilir: Windows, adı yalın yazılan programı önce çalışılan klasörde arar
export const POWERSHELL = path.join(duz(process.env.SystemRoot || 'C:/Windows'), 'System32/WindowsPowerShell/v1.0/powershell.exe');
const KAYNAK = path.join(import.meta.dirname, 'win/yardimci.cs').replace(/['\u2018-\u201b]/g, '$&$&');   // PowerShell'de tek tırnak iki kez yazılır
const yardimci = (is, secenek) => spawn(POWERSHELL, ['-NoProfile', '-NonInteractive', '-InputFormat', 'None', '-Command', `$ErrorActionPreference='Stop'; Add-Type -LiteralPath '${KAYNAK}'; [Clue]::${is}()`], { windowsHide: true, ...secenek });

// Açık ajanlar: [{ pid, ust, klasor, komut: [program, ...] }]. Yardımcı ilk soruda açılır, bir süre sorulmazsa kapanır.
let y = null, cevapsiz = 0;   // hiç cevap vermeden kapanan yardımcılar: PowerShell'i kısıtlı bir bilgisayarda her bakışta yeniden denenmez
const BOS = 20e3, SINIR = 15e3, DENEME = 3;
function islemYardimcisi() {
  const c = yardimci('Islemler', { stdio: ['pipe', 'pipe', 'ignore'] }), x = { c, kalan: '', bekleyen: [], zaman: null };
  const bitti = () => { if (!x.cevap && !x.kapandi) cevapsiz++; x.kapandi = true; if (y === x) y = null; clearTimeout(x.zaman); for (const ok of x.bekleyen.splice(0)) ok([]); };
  c.stdin.on('error', () => {}); c.on('error', bitti); c.on('close', bitti);
  c.stdout.setEncoding('utf8');
  c.stdout.on('data', (d) => { x.kalan += d; const l = x.kalan.split('.\n'); x.kalan = l.pop(); if (l.length) { x.cevap = true; cevapsiz = 0; } for (const s of l) x.bekleyen.shift()?.(s.split('\n').filter(Boolean).map(coz)); });   // satırlar base64, içlerinde nokta olmaz
  for (const h of [c, c.stdin, c.stdout]) h.unref();   // Node'u açık tutmaz
  return x;
}
const metin = (s) => Buffer.from(s, 'base64').toString('utf8');
const coz = (s) => { const [pid, ust, klasor, komut] = s.split('\t'); return { pid: +pid, ust: +ust, klasor: duz(metin(klasor)).replace(/(?<!:)\/$/, ''), komut: metin(komut).split('\0') }; };
export function acikIslemler() {
  if (!y && cevapsiz >= DENEME) return Promise.resolve([]);
  const x = y ??= islemYardimcisi(); clearTimeout(x.zaman);
  x.zaman = setTimeout(() => { if (y === x) y = null; x.c.stdin.end(); }, BOS); x.zaman.unref();
  return new Promise((ok) => { const z = setTimeout(() => { ok([]); x.c.kill(); }, SINIR); x.bekleyen.push((l) => { clearTimeout(z); ok(l); }); x.c.stdin.write('\n'); });
}
