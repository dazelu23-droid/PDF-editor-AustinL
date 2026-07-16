import { chromium } from "playwright";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { existsSync, mkdirSync } from "node:fs";

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const shotDir = path.join(__dirname, "shots");
if (!existsSync(shotDir)) mkdirSync(shotDir, { recursive: true });

const browser = await chromium.launch();
const page = await browser.newPage({ viewport: { width: 1400, height: 900 } });

const consoleErrors = [];
page.on("console", (m) => { if (m.type() === "error") consoleErrors.push(m.text()); });
page.on("pageerror", (e) => consoleErrors.push("pageerror: " + e.message));

async function shot(name) {
  await page.screenshot({ path: path.join(shotDir, name) });
  console.log("screenshot:", name);
}

await page.goto("http://localhost:5173/");
await page.waitForSelector("text=Open a PDF to get started.");

// Upload the fragmented PDF.
const [fc] = await Promise.all([
  page.waitForEvent("filechooser"),
  page.click("text=Open PDF…"),
]);
await fc.setFiles(path.join(__dirname, "fragmented.pdf"));
await page.waitForSelector(".viewer-page img");
await page.waitForTimeout(400);
await shot("d01-uploaded.png");

// Activate the edit-text tool and check how many LINE blocks we got (should be 3, not 20).
await page.click('button[title="Edit existing text (click a line)"]');
await page.waitForSelector(".text-hit");
await page.waitForTimeout(300);
const hitCount = await page.locator(".text-hit").count();
console.log("LINE blocks detected:", hitCount);
await shot("d02-line-targets.png");

const vp = page.locator(".viewer-page");
const hits = page.locator(".text-hit");
const h0 = await hits.nth(0).boundingBox();
const h1 = await hits.nth(1).boundingBox();
const h2 = await hits.nth(2).boundingBox();

// ---- Test 1: single click on the heading line (center of its hit target) ----
await page.mouse.click(h0.x + h0.width / 2, h0.y + h0.height / 2);
await page.waitForSelector(".textedit-area");
await page.locator(".textedit-area").fill("Replaced Heading");
await page.click("text=Save");
await page.waitForTimeout(400);
await shot("d03-after-single-edit.png");

// ---- Test 2: drag a window over the two body lines ----
// Start a little up-left of line 2, end down-right of line 3.
const sx = h1.x - 10;
const sy = h1.y - 8;
const ex = h2.x + h2.width + 10;
const ey = h2.y + h2.height + 8;
await page.mouse.move(sx, sy);
await page.mouse.down();
await page.mouse.move(ex, ey, { steps: 10 });
await page.waitForTimeout(200);
await shot("d04-dragging.png");
await page.mouse.up();
await page.waitForTimeout(400);

const selectedCount = await page.locator(".text-hit.selected").count();
console.log("selected line blocks:", selectedCount);

// Region editor should be open; overwrite and save.
await page.waitForSelector(".textedit-area");
await page.locator(".textedit-area").fill("Both body lines replaced by a drag selection.");
await page.click("text=Save");
await page.waitForTimeout(500);
await shot("d05-after-region-edit.png");

console.log("CONSOLE_ERRORS:", JSON.stringify(consoleErrors));
await browser.close();
