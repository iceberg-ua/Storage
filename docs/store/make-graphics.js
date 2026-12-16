// Makes the Google Play graphics in docs/store/graphics/ (docs/publishing.md, "Graphics"):
//   icon-512.png                       the store icon, from Resources/AppIcon
//   feature-<lang>.png                 the 1024 × 500 feature graphic, per language
//   screenshots/<lang>/<name>.png      each phone screenshot in screenshots/<lang>/, framed
//                                      at 1080 × 1920 under its caption from captions.json
// Run from the repo root with Playwright installed: node docs/store/make-graphics.js
const fs = require('fs');
const path = require('path');
const { chromium } = require('playwright');

const store = __dirname;
const root = path.resolve(store, '..', '..');
const out = path.join(store, 'graphics');
const fonts = path.join(root, 'src', 'Storage.App', 'Resources', 'Fonts');
const appIcon = path.join(root, 'src', 'Storage.App', 'Resources', 'AppIcon');

const teal = '#0F6E6E', canvas = '#F6F4EF', ink = '#1C1B19', soft = '#DCEDEA';
const langs = ['en', 'uk', 'de'];
const names = { en: 'Komora', uk: 'Комора', de: 'Komora' };
const taglines = {
  en: ['Snap.', 'Organise.', 'Find.'],
  uk: ['Фотографуй.', 'Організовуй.', 'Знаходь.'],
  de: ['Fotografieren.', 'Organisieren.', 'Wiederfinden.'],
};

// Inlined: a page set from a string may not read file:// URLs.
const dataUrl = (file, type) => `data:${type};base64,${fs.readFileSync(file).toString('base64')}`;
const url = f => dataUrl(path.join(fonts, f), 'font/ttf');
// Jakarta has no Cyrillic, so Manrope draws it, as in the app.
const fontCss = [['Regular', 400], ['Bold', 700], ['ExtraBold', 800]].map(([w, n]) => `
  @font-face { font-family: Jakarta; font-weight: ${n}; src: url(${url(`PlusJakartaSans-${w}.ttf`)}); }
  @font-face { font-family: Manrope; font-weight: ${n}; src: url(${url(`Manrope-${w}.ttf`)}); }`).join('');
// The feature graphic's own font, for Latin and Cyrillic alike: Comfortaa, a variable font
// (300–700), kept beside this script with its licence.
const featureFontCss = `
  @font-face { font-family: Comfortaa; font-weight: 300 700; src: url(${dataUrl(path.join(store, 'fonts', 'Comfortaa.ttf'), 'font/ttf')}); }`;
const base = `<style>${fontCss}${featureFontCss}
  * { margin: 0; box-sizing: border-box; }
  body { font-family: Jakarta, Manrope, sans-serif; overflow: hidden; }</style>`;

// The white mark and ring from appiconfg.svg, cropped to the 72 units a launcher shows.
const mark = fs.readFileSync(path.join(appIcon, 'appiconfg.svg'), 'utf8')
  .replace(/<\?xml[^>]*>/, '').replace(/<!--[\s\S]*?-->/g, '')
  .replace(/width="456" height="456" viewBox="0 0 108 108"/, 'viewBox="18 18 72 72" width="100%" height="100%"');

async function shot(page, html, width, height, file) {
  await page.setViewportSize({ width, height });
  await page.setContent(base + html, { waitUntil: 'load' });
  await page.evaluate(() => document.fonts.ready);
  fs.mkdirSync(path.dirname(file), { recursive: true });
  await page.screenshot({ path: file });
  console.log(path.relative(root, file));
}

function icon() {
  return `<div style="width:512px;height:512px;background:${teal}">${mark}</div>`;
}

function feature(lang) {
  return `<div style="width:1024px;height:500px;background:${teal};display:flex;align-items:center;padding:0 96px;gap:64px;font-family:Comfortaa">
    <div style="width:240px;height:240px;flex:none">${mark}</div>
    <div style="color:#fff">
      <div style="font-size:96px;font-weight:700;letter-spacing:-1px;line-height:1">${names[lang]}</div>
      <div style="font-size:34px;font-weight:600;line-height:1.3;margin-top:22px;color:${soft}">${taglines[lang].join('<br>')}</div>
    </div></div>`;
}

function framed(caption, image) {
  return `<div style="width:1080px;height:1920px;background:${canvas};display:flex;flex-direction:column;align-items:center">
    <div style="height:400px;display:flex;align-items:center;padding:0 90px;text-align:center;
                font-size:68px;font-weight:800;letter-spacing:-1px;line-height:1.15;color:${ink}">${caption}</div>
    <img src="${image}" style="height:1440px;border-radius:56px;border:10px solid ${ink};
                                box-shadow:0 30px 80px rgba(15,110,110,.28)">
  </div>`;
}

(async () => {
  const browser = await chromium.launch();
  const page = await browser.newPage({ deviceScaleFactor: 1 });
  await shot(page, icon(), 512, 512, path.join(out, 'icon-512.png'));
  for (const lang of langs)
    await shot(page, feature(lang), 1024, 500, path.join(out, `feature-${lang}.png`));

  const captions = JSON.parse(fs.readFileSync(path.join(store, 'captions.json'), 'utf8'));
  for (const lang of langs) {
    const dir = path.join(store, 'screenshots', lang);
    if (!fs.existsSync(dir)) continue;
    for (const file of fs.readdirSync(dir).filter(f => f.endsWith('.png')).sort()) {
      // 1-home.png → "home": the number only orders the files.
      const key = file.replace(/^\d+-/, '').replace(/\.png$/, '');
      const caption = captions[key]?.[lang];
      if (!caption) { console.warn(`No caption for ${key} in ${lang}: skipped ${file}`); continue; }
      const image = dataUrl(path.join(dir, file), 'image/png');
      await shot(page, framed(caption, image), 1080, 1920, path.join(out, 'screenshots', lang, file));
    }
  }
  await browser.close();
})();
