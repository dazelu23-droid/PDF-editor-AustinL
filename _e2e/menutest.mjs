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

// No side rail should exist anymore.
const railGone = await page.locator(".tool-rail").count();
console.log("tool-rail elements (should be 0):", railGone);

// Menu bar present?
await page.waitForSelector(".menu-bar");
console.log("menu-bar present");

// Upload via File menu
await page.click(".menu-btn:has-text('File')");
await page.waitForTimeout(150);
await shot("m01-file-menu.png");

const [fc] = await Promise.all([
  page.waitForEvent("filechooser"),
  page.click(".menu-item:has-text('Open')"),
]);
await fc.setFiles(path.join(__dirname, "texted.pdf"));
await page.waitForSelector(".viewer-page img");
await page.waitForTimeout(400);
await shot("m02-loaded.png");

// Open Tools menu, pick Highlight
await page.click(".menu-btn:has-text('Tools')");
await page.waitForTimeout(150);
await shot("m03-tools-menu.png");
await page.click(".menu-item:has-text('Highlight')");
await page.waitForTimeout(200);

// Check status bar reflects the active tool
const status = await page.locator(".status-bar").textContent();
console.log("status bar:", status?.replace(/\s+/g, " ").trim());

// Open Tools menu again, confirm Highlight is checked
await page.click(".menu-btn:has-text('Tools')");
await page.waitForTimeout(150);
const checked = await page.locator(".menu-item:has-text('Highlight') .menu-item-check").textContent();
console.log("Highlight check text:", JSON.stringify(checked));
await shot("m04-tools-highlight-checked.png");
await page.mouse.click(10, 400); // close menu via catcher

// Open View menu, zoom in a couple times
await page.click(".menu-btn:has-text('View')");
await page.waitForTimeout(100);
await page.click(".menu-item:has-text('Zoom In')");
await page.waitForTimeout(100);
await page.click(".menu-btn:has-text('View')");
await page.waitForTimeout(100);
await page.click(".menu-item:has-text('Rotate Page')");
await page.waitForTimeout(200);
await shot("m05-after-zoom-rotate.png");

// Edit menu -> Edit Existing Text
await page.click(".menu-btn:has-text('Edit')");
await page.waitForTimeout(150);
await shot("m06-edit-menu.png");
await page.click(".menu-item:has-text('Edit Existing Text')");
await page.waitForSelector(".text-hit");
await page.waitForTimeout(200);
await shot("m07-text-targets.png");

console.log("CONSOLE_ERRORS:", JSON.stringify(consoleErrors));
await browser.close();
