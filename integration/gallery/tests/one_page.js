// Does every unit's printed sheet fit its page? Opens the gallery in Chromium,
// makes the sheet of every plate (all loadouts, the first and the last one)
// and measures it. About 20 seconds; needs Playwright.
//
//   node integration/gallery/tests/one_page.js [Gallery folder]
const path = require('path');
const {pathToFileURL} = require('url');
const {chromium} = require('playwright');
(async () => {
  const folder = path.resolve(process.argv[2] || path.join(__dirname, '..', 'SEST_Gallery', 'Gallery'));
  const browser = await chromium.launch();
  const page = await browser.newPage({viewport: {width: 1400, height: 900}});
  const errors = [];
  page.on('pageerror', e => errors.push(e.message));
  await page.goto(pathToFileURL(path.join(folder, 'gallery.html')).href);
  await page.waitForTimeout(600);
  const result = await page.evaluate(() => {
    const over = [], sizes = {};
    let sheets = 0;
    for (const {asset_id} of CATALOGUE.assets) {
      history.replaceState(null, '', '#asset=' + asset_id);
      window.dispatchEvent(new HashChangeEvent('hashchange'));
      const list = () => document.querySelector('#sheetLoadout');
      const keys = list() ? [...list().options].map(o => o.value) : [''];
      for (const key of new Set([keys[0], keys[1] ?? keys[0], keys[keys.length - 1]])) {
        if (list()) { list().value = key; list().onchange(); }
        window.dispatchEvent(new Event('beforeprint'));
        const sheet = document.querySelector('#sheet');
        const tooBig = e => e.scrollHeight > e.clientHeight + 1 || e.scrollWidth > e.clientWidth + 1;
        if (!sheet.innerHTML || [sheet, ...sheet.querySelectorAll('.s-col')].some(tooBig)) over.push(asset_id + (key && ' ' + key));
        const how = sheet.style.fontSize + (sheet.querySelector('.s-more') ? ', lists shortened' : '');
        sizes[how] = (sizes[how] || 0) + 1;
        sheets++;
        window.dispatchEvent(new Event('afterprint'));
      }
    }
    return {sheets, over, sizes};
  });
  // Two of the fullest, through the browser's own print.
  for (const id of ['arleigh_burke', 'fa18f']) for (const format of ['A4', 'Letter']) {
    await page.goto(pathToFileURL(path.join(folder, 'gallery.html')).href + '#asset=' + id);
    await page.reload();
    await page.waitForTimeout(400);
    const pdf = await page.pdf({format, landscape: true, printBackground: true});
    const pages = (pdf.toString('latin1').match(/\/Type\s*\/Page[^s]/g) || []).length;
    if (pages !== 1) result.over.push(`${id} ${format}: ${pages} pages`);
  }
  await browser.close();
  console.log(JSON.stringify({...result, errors}, null, 1));
  process.exit(result.over.length || errors.length ? 1 : 0);
})();
