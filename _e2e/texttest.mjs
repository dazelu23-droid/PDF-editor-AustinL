import { chromium } from "playwright";
import path from "node:path";
import { fileURLToPath } from "node:url";

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const shotDir = path.join(__dirname, "shots");
import { existsSync, mkdirSync } from "node:fs";
if (!existsSync(shotDir)) mkdirSync(shotDir, { recursive: true });

const browser = await chromium.launch();
const page = await browser.newPage({ viewport: { width: 1400, height: 900 } });

const consoleErrors = [];
page.on("console", (msg) => {
  if (msg.type() === "error") consoleErrors.push(msg.text());
});
page.on("pageerror", (err) => consoleErrors.push("pageerror: " + err.message));

async function shot(name) {
  await page.screenshot({ path: path.join(shotDir, name), fullPage: false });
  console.log("screenshot:", name);
}

await page.goto("http://localhost:5173/");
await page.waitForSelector("text=Open a PDF to get started.");

// Upload the text-bearing test PDF (already exists from earlier)
const [fileChooser] = await Promise.all([
  page.waitForEvent("filechooser"),
  page.click("text=Open PDF…"),
]);
await fileChooser.setFiles(path.join(__dirname, "texted.pdf"));
await page.waitForSelector(".viewer-page img");
await page.waitForTimeout(500);
await shot("01-uploaded.png");

// Activate the Edit-existing-text tool
await page.click('button[title="Edit existing text (click a line)"]');
await page.waitForSelector(".text-hit");
await page.waitForTimeout(300);
await shot("02-text-targets.png");

// Count hit targets
const count = await page.locator(".text-hit").count();
console.log("text-hit count:", count);

// Edit the heading block
page.once("dialog", async (dialog) => {
  await dialog.accept("My New Title");
});
await page.locator(".text-hit").first().click();
await page.waitForTimeout(600);
await shot("03-edited.png");

console.log("CONSOLE_ERRORS:", JSON.stringify(consoleErrors));

await browser.close();
