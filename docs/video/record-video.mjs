// Records the four segments of the Pronoia demo as .webm clips via Playwright.
import { chromium } from 'playwright';
import { fileURLToPath } from 'url';
import path from 'path';

const here = path.dirname(fileURLToPath(import.meta.url));
const out = path.join(here, 'clips');
const fileUrl = (p) => 'file:///' + p.replace(/\\/g, '/');

const browser = await chromium.launch();

async function record(name, fn) {
  const context = await browser.newContext({
    viewport: { width: 1280, height: 720 },
    recordVideo: { dir: out, size: { width: 1280, height: 720 } }
  });
  const page = await context.newPage();
  await fn(page);
  const video = page.video();
  await context.close();
  await video.saveAs(path.join(out, `${name}.webm`));
  console.log(`recorded ${name}`);
}

await record('1-intro', async (page) => {
  await page.goto(fileUrl(path.join(here, 'pronoia-cover.html')));
  await page.waitForTimeout(6000);
});

await record('2-terminal', async (page) => {
  await page.goto(fileUrl(path.join(here, 'terminal-replay.html')));
  await page.waitForFunction(() => document.title === 'REPLAY-DONE', null, { timeout: 90000 });
  await page.waitForTimeout(600);
});

await record('3-dashboard', async (page) => {
  await page.goto('http://localhost:5221', { waitUntil: 'networkidle' });
  await page.waitForTimeout(4000);

  await page.evaluate(() => {
    const cap = document.createElement('div');
    cap.id = 'vidcap';
    cap.style.cssText = 'position:fixed;left:0;right:0;bottom:0;height:56px;background:rgba(13,27,42,.93);' +
      'border-top:1px solid #2e4a66;display:flex;align-items:center;justify-content:center;' +
      'font-family:Segoe UI,sans-serif;font-size:21px;color:#7fd8d8;z-index:9999;text-align:center;';
    cap.textContent = 'The operator dashboard: live sensors with drift sparklines — vibration is the amber line';
    document.body.appendChild(cap);
  });
  await page.waitForTimeout(6000);

  // scroll to the approval queue
  await page.evaluate(() => {
    [...document.querySelectorAll('h5')].find(h => h.textContent.includes('Approval Queue'))
      ?.scrollIntoView({ behavior: 'smooth', block: 'start' });
  });
  await page.evaluate(() => { document.getElementById('vidcap').textContent =
    'The Diagnostician flagged it; the Planner cited the manual — Grounded via Foundry IQ'; });
  await page.waitForTimeout(6000);

  await page.evaluate(() => { document.getElementById('vidcap').textContent =
    'The agents cannot act on equipment — approval is a human’s button'; });
  await page.locator('button:has-text("Approve")').first().scrollIntoViewIfNeeded();
  await page.waitForTimeout(3000);
  await page.locator('button:has-text("Approve")').first().click();
  await page.waitForTimeout(2500);

  await page.evaluate(() => {
    [...document.querySelectorAll('h5')].find(h => h.textContent.includes('Recently Resolved'))
      ?.scrollIntoView({ behavior: 'smooth', block: 'center' });
    document.getElementById('vidcap').textContent = 'Approved — recorded with the decision trail. The queue is the audit log.';
  });
  await page.waitForTimeout(4500);
});

await record('4-outro', async (page) => {
  await page.goto(fileUrl(path.join(here, 'outro.html')));
  await page.waitForTimeout(9000);
});

await browser.close();
console.log('all clips recorded');
