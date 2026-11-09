import assert from "node:assert/strict";
import { spawn, spawnSync } from "node:child_process";
import { copyFile, mkdir, readdir, readFile, rm, writeFile } from "node:fs/promises";
import { createRequire } from "node:module";
import { homedir } from "node:os";
import { delimiter, dirname, join, resolve } from "node:path";
import test, { after, before } from "node:test";
import { fileURLToPath } from "node:url";
import { gunzipSync } from "node:zlib";

const root = resolve(dirname(fileURLToPath(import.meta.url)), "..", "..", "..");
const scriptsDirectory = join(root, "src", "Dmn.Scripts");
const requireFromScripts = createRequire(join(scriptsDirectory, "package.json"));
const { chromium } = requireFromScripts("playwright");
const initializer = await readFile(
  join(scriptsDirectory, "dist", "Hasseware.AspNetCore.Components.Dmn.lib.module.js"),
);
const iconManifest = JSON.parse(await readFile(join(root, "icons", "dmn-icons.json"), "utf8"));
const stylesheet = (await Promise.all(["DmnTheme", "DmnCanvas", "DmnShapes", "DmnAccessibility", "DmnLabelEditor"]
  .map((name) => readFile(join(root, "src", "Dmn", "wwwroot", "css", `${name}.css`), "utf8")))).join("\n");
let browser;

before(async () => {
  browser = await chromium.launch({ headless: true });
});

after(async () => {
  await browser?.close();
});

async function createPage(media = {}) {
  const page = await browser.newPage({ viewport: { width: 1100, height: 800 } });
  await page.emulateMedia(media);
  await page.setContent(`
    <style>
      body { margin: 0; width: 2400px; height: 3400px; }
      #host { position: absolute; top: 800px; left: 600px; width: 600px; }
    </style>
    <style>${stylesheet}</style>
    <div id="host">
      <div id="diagram" class="dmn-diagram">
        <svg class="dmn-diagram__canvas" viewBox="0 0 600 200">
          <g id="svg-item" class="dmn-diagram__shape" role="button" tabindex="0"
             data-dmn-type="shape" data-dmn-key="shape" aria-pressed="false">
            <rect id="outline" class="dmn-diagram__outline" x="10" y="10" width="160" height="80"
                  fill="white" stroke="currentColor"></rect>
            <text id="shape-text" class="dmn-diagram__text" x="20" y="40">Decision</text>
          </g>
          <g id="edge" class="dmn-diagram__edge" role="button" tabindex="-1"
             data-dmn-type="edge" data-dmn-key="edge" aria-pressed="false">
            <polyline id="edge-hit" class="dmn-diagram__edge-hit" points="170,50 260,50"
                      fill="none" stroke="transparent" stroke-width="12"></polyline>
            <polyline id="edge-line" class="dmn-diagram__edge-line" points="170,50 260,50"
                      fill="none" stroke="currentColor"></polyline>
          </g>
        </svg>
        <div id="list-item" class="dmn-diagram__list-item" role="button" tabindex="0"
             data-dmn-type="shape" data-dmn-key="unplaced" aria-pressed="false">Unplaced</div>
      </div>
      <div id="outside" role="button" tabindex="0">Outside</div>
    </div>
  `);
  await page.evaluate(async (source) => {
    const bridge = await import(`data:text/javascript;base64,${source}`);
    window.dmnModule = bridge;
    window.dmnKeyEvents = [];
    bridge.afterWebStarted({
      registerCustomEventType(name, options) {
        if (name === "dmndiagramhistory" && options.browserEventName === "dmnhistory") {
          return;
        }
        if (name !== "dmndiagramkeydown" || options.browserEventName !== "keydown") {
          throw new Error("Unexpected DMN keyboard registration");
        }
        document.addEventListener("keydown", (event) => {
          const args = options.createEventArgs(event);
          window.dmnKeyEvents.push({ ...args, prevented: event.defaultPrevented });
        });
      },
    });
  }, initializer.toString("base64"));
  return page;
}

test("JointJS DRD keeps supplied geometry and routes selection, inspection, and guarded moves", async () => {
  const page = await createPage();
  try {
    await page.evaluate(() => {
      const surface = document.createElement("div");
      surface.id = "joint-surface";
      surface.className = "dmn-diagram-surface";
      surface.style.width = "600px";
      surface.innerHTML = '<div class="dmn-diagram-fallback"><svg class="dmn-diagram__canvas"></svg></div><div id="joint-canvas" class="dmn-joint-diagram"></div>';
      document.body.append(surface);

      const view = {
        name: "Review",
        useAlternativeInputDataShape: false,
        viewport: { x: 0, y: 0, width: 150, height: 100 },
        shapes: [
          { key: "decision", kind: 1, name: "Review budget", bounds: { x: 10, y: 10, width: 60, height: 40 }, isSelected: false },
          { key: "listed-input", kind: 2, name: "Budget", bounds: { x: 3, y: 4, width: 20, height: 12 }, isListedInputData: true, isSelected: false },
        ],
        edges: [
          {
            key: "requirement",
            kind: 1,
            sourceShapeKey: "listed-input",
            targetShapeKey: "decision",
            waypoints: [{ x: 70, y: 30 }, { x: 100, y: 30 }],
            associationDirection: 0,
            isSelected: false,
          },
        ],
      };
      window.dmnJointView = view;
      window.dmnJointEvents = [];
      window.dmnJointGuard = { sourceIdentity: "test-source", generation: 3, revision: 7 };
      window.dmnModule.mountDmnJointDiagram(
        document.getElementById("joint-canvas"),
        view,
        window.dmnJointGuard,
        false,
        {
          invokeMethodAsync(method, ...args) {
            window.dmnJointEvents.push({ method, args });
            return Promise.resolve(method === "MoveShapeAsync");
          },
        },
      );
    });

    await page.waitForSelector("#joint-canvas[data-dmn-mounted='true']");
    assert.equal(await page.locator("#joint-surface").getAttribute("data-dmn-joint-mounted"), "true");
    assert.equal(await page.locator("#joint-surface .dmn-diagram__canvas").evaluate((element) => getComputedStyle(element).display), "none");
    assert.match(await page.locator("#joint-canvas .joint-layers").getAttribute("transform") ?? "", /matrix|scale|translate/);
    const shape = page.locator("#joint-canvas [data-dmn-key='decision']");
    assert.equal(await shape.getAttribute("aria-label"), "Decision: Review budget");
    assert.equal(await shape.getAttribute("transform"), "translate(10,10)");
    assert.equal(await page.locator("#joint-canvas .joint-link").count(), 1, "only the dependency edge renders as a link; listed-input dividers are shape decor");
    const canvasText = await page.locator("#joint-canvas").textContent();
    assert.ok(canvasText.includes("Budget"), await page.locator("#joint-canvas").evaluate((element) => element.innerHTML));

    await shape.click();
    await shape.focus();
    await page.keyboard.press("Enter");
    await page.waitForFunction(() => window.dmnJointEvents.length >= 2);
    const calls = await page.evaluate(() => window.dmnJointEvents);
    assert.equal(calls[0].method, "SelectAsync");
    assert.deepEqual(calls[0].args, ["decision", 0, 0, { sourceIdentity: "test-source", generation: 3, revision: 7 }]);
    assert.equal(calls[1].method, "InspectAsync");
    assert.deepEqual(calls[1].args, ["decision", 0, { sourceIdentity: "test-source", generation: 3, revision: 7 }]);

    await shape.focus();
    const navigationPrevented = await page.evaluate(() => {
      const event = new KeyboardEvent("keydown", { key: "ArrowRight", bubbles: true, cancelable: true });
      document.activeElement.dispatchEvent(event);
      return event.defaultPrevented;
    });
    assert.equal(navigationPrevented, true);
    assert.equal(await page.evaluate(() => document.activeElement.getAttribute("data-dmn-key")), "requirement");

    const box = await shape.boundingBox();
    assert.ok(box);
    await page.mouse.move(box.x + box.width / 2, box.y + box.height / 2);
    await page.mouse.down();
    await page.mouse.move(box.x + box.width / 2 + 36, box.y + box.height / 2 + 18);
    await page.mouse.up();
    await page.waitForFunction(() => window.dmnJointEvents.some((event) => event.method === "MoveShapeAsync"));
    const move = await page.evaluate(() => window.dmnJointEvents.find((event) => event.method === "MoveShapeAsync"));
    assert.equal(move.args[0], "decision");
    assert.ok(move.args[1] > 10);
    assert.ok(move.args[2] > 10);
    assert.deepEqual(move.args[3], { sourceIdentity: "test-source", generation: 3, revision: 7 });

    await page.evaluate(() => window.dmnModule.updateDmnJointDiagram(
      document.getElementById("joint-canvas"),
      window.dmnJointView,
      window.dmnJointGuard,
      true,
    ));
    const readOnlyShape = page.locator("#joint-canvas [data-dmn-key='decision']");
    const readOnlyBox = await readOnlyShape.boundingBox();
    assert.ok(readOnlyBox);
    await page.mouse.move(readOnlyBox.x + readOnlyBox.width / 2, readOnlyBox.y + readOnlyBox.height / 2);
    await page.mouse.down();
    await page.mouse.move(readOnlyBox.x + readOnlyBox.width / 2 + 36, readOnlyBox.y + readOnlyBox.height / 2 + 18);
    await page.mouse.up();
    assert.equal(await page.evaluate(() => window.dmnJointEvents.filter((event) => event.method === "MoveShapeAsync").length), 1);

    await page.evaluate(() => window.dmnModule.disposeDmnJointDiagram(document.getElementById("joint-canvas")));
    assert.equal(await page.locator("#joint-canvas").getAttribute("data-dmn-mounted"), null);
    assert.equal(await page.locator("#joint-surface").getAttribute("data-dmn-joint-mounted"), null);
    assert.notEqual(await page.locator("#joint-surface .dmn-diagram__canvas").evaluate((element) => getComputedStyle(element).display), "none");
  } finally {
    await page.close();
  }
});

async function createEditingPage() {
  const page = await createPage();
  await page.evaluate(() => {
    const surface = document.createElement("div");
    surface.className = "dmn-diagram-surface";
    surface.style.cssText = "position:fixed;inset:0 auto auto 0;width:900px;background:white;";
    surface.innerHTML = '<div id="editing-canvas" class="dmn-joint-diagram"></div>';
    document.body.append(surface);
    window.editingView = {
      name: "Authoring", useAlternativeInputDataShape: false,
      viewport: { x: 0, y: 0, width: 900, height: 500 },
      shapes: [
        { key: "input", kind: 2, name: "Applicant", bounds: { x: 50, y: 50, width: 140, height: 70 }, isSelected: false },
        { key: "decision", kind: 1, name: "Eligibility", bounds: { x: 400, y: 200, width: 160, height: 80 }, isSelected: false },
      ],
      edges: [{ key: "edge", kind: 1, sourceShapeKey: "input", targetShapeKey: "decision",
        waypoints: [{ x: 190, y: 85 }, { x: 300, y: 85 }, { x: 400, y: 240 }], associationDirection: 0, isSelected: false }],
    };
    window.editingCalls = [];
    window.editingGuard = { sourceIdentity: "editing", generation: "one", revision: 1, stateVersion: 1 };
    window.editingOptions = { diagramKey: "one", armedTool: null, selectedKeys: [] };
    window.refreshEditing = (readOnly = false) => window.dmnModule.updateDmnJointDiagram(
      document.getElementById("editing-canvas"), window.editingView, window.editingGuard, readOnly, window.editingOptions);
    window.dmnModule.mountDmnJointDiagram(document.getElementById("editing-canvas"), window.editingView,
      window.editingGuard, false, {
        async invokeMethodAsync(method, ...args) {
          window.editingCalls.push({ method, args });
          if (method === "SelectManyAsync") {
            const changed = JSON.stringify(window.editingOptions.selectedKeys) !== JSON.stringify(args[0]);
            window.editingOptions.selectedKeys = args[0];
            window.editingGuard = { ...window.editingGuard, stateVersion: window.editingGuard.stateVersion + (changed ? 1 : 0) };
            window.refreshEditing();
            if (window.holdSelection) await new Promise(resolve => { window.releaseSelection = resolve; });
            return window.editingGuard;
          }
          if (method === "EditAsync" && window.rejectEditing) return false;
          return true;
        },
      }, window.editingOptions);
  });
  return page;
}

async function addService(page) {
  await page.evaluate(() => {
    window.editingView.shapes.push({ key: "service", kind: 5, name: "Service",
      bounds: { x: 600, y: 320, width: 260, height: 160 }, dividerY: 400, isSelected: false });
    window.refreshEditing();
  });
}

test("DRD rendering profile", { skip: process.env.DMN_RENDER_PROFILE !== "1" }, async () => {
  const page = await createEditingPage();
  try {
    console.log(`DMN profile: Chromium ${browser.version()}, viewport 1100x800, 900px canvas`);
    for (const count of [50, 250, 500]) {
      const results = await page.evaluate(async (size) => {
        const host = document.getElementById("editing-canvas");
        const source = host.querySelector('[data-dmn-key="decision"]');
        const frame = () => new Promise(resolve => requestAnimationFrame(resolve));
        const extraShapes = Array.from({ length: size - 2 }, (_, index) => ({
          key: `extra${index}`, kind: 1, name: `Decision ${index}`,
          bounds: { x: 900 + index % 20 * 180, y: Math.floor(index / 20) * 100, width: 140, height: 70 },
        }));
        const extraEdges = extraShapes.slice(1).map((shape, index) => ({
          key: `extraEdge${index}`, kind: 1, sourceShapeKey: extraShapes[index].key, targetShapeKey: shape.key,
          waypoints: [{ x: extraShapes[index].bounds.x + 140, y: extraShapes[index].bounds.y + 35 },
            { x: shape.bounds.x, y: shape.bounds.y + 35 }],
        }));
        window.editingView = { ...window.editingView, shapes: window.editingView.shapes.slice(0, 2).concat(extraShapes),
          edges: window.editingView.edges.slice(0, 1).concat(extraEdges) };
        window.editingOptions.contextualActions = true;
        const start = performance.now();
        window.refreshEditing();
        await frame();
        await frame();
        const viewToPaintMs = performance.now() - start;
        const rect = source.getBoundingClientRect();
        const x = rect.x + rect.width / 2;
        const y = rect.y + rect.height / 2;
        const pointer = (type, left, top) => source.dispatchEvent(new PointerEvent(type, {
          bubbles: true, cancelable: true, pointerId: 1, pointerType: "mouse",
          clientX: left, clientY: top, button: 0, buttons: type === "pointerup" ? 0 : 1,
        }));
        pointer("pointerdown", x, y);
        pointer("pointerup", x, y);
        await frame();
        await frame();
        let labelReads = 0;
        let mutations = 0;
        const observer = new MutationObserver(records => { mutations += records.length; });
        const original = Element.prototype.getAttribute;
        Element.prototype.getAttribute = function (name) {
          if (name === "aria-label" && this.matches("[data-dmn-key]")) labelReads++;
          return original.call(this, name);
        };
        observer.observe(host, { attributes: true, childList: true, subtree: true });
        const times = [];
        try {
          pointer("pointerdown", x, y);
          for (let index = 0; index < 36; index++) {
            const before = performance.now();
            pointer("pointermove", x + 15 + index * 2, y + index);
            await frame();
            times.push(performance.now() - before);
          }
          pointer("pointercancel", x, y);
          await frame();
        } finally {
          observer.disconnect();
          Element.prototype.getAttribute = original;
        }
        times.sort((left, right) => left - right);
        return { size, viewToPaintMs, medianMs: times[Math.floor(times.length / 2)],
          p95Ms: times[Math.ceil(times.length * 0.95) - 1], overBudget: times.filter(time => time > 20).length,
          labelReads, mutations };
      }, count);
      assert.ok(results.mutations > 0, "drag must update canvas DOM");
      console.log(JSON.stringify(results));
      assert.equal(results.labelReads, 0, "geometry previews must not scan rendered cells for accessible names");
    }
  } finally { await page.close(); }
});

test("host contextual actions track selection and viewport, refuse stale dispatch and disappear on read-only", async () => {
  const page = await createEditingPage();
  try {
    await page.evaluate(() => {
      window.editingOptions.contextualActions = true;
      window.refreshEditing();
    });
    const decision = page.locator('#editing-canvas [data-dmn-key="decision"]');
    await decision.hover();
    await page.waitForFunction(() => window.editingCalls.some(call => call.method === "ContextualActionsChangedAsync"));
    assert.equal(await page.evaluate(() => window.editingCalls.filter(call => call.method === "ContextualActionsChangedAsync").at(-1).args[0]), null);
    assert.equal(await page.locator('[data-dmn-handle="connect"]').count(), 1);
    await decision.click();
    await page.waitForFunction(() => window.editingCalls.some(call => call.method === "ContextualActionsChangedAsync" && call.args[0]?.key === "decision"));
    const first = await page.evaluate(() => window.editingCalls.filter(call => call.method === "ContextualActionsChangedAsync").at(-1).args[0]);
    assert.deepEqual(first.appendKinds, [1, 2, 4]);
    assert.equal(await page.locator('[data-dmn-handle="append"]').count(), 0);
    const box = await decision.locator('[joint-selector="body"]').boundingBox();
    assert.ok(Math.abs(first.x - box.x) < 1, JSON.stringify({ first, box }));
    assert.ok(Math.abs(first.y - box.y) < 1, JSON.stringify({ first, box }));
    // Playwright's painted body bounds include its 1.5px non-scaling stroke.
    assert.ok(Math.abs(first.width - box.width) < 2, JSON.stringify({ first, box }));
    await page.evaluate(() => window.dmnModule.executeDmnViewportCommand(document.getElementById("editing-canvas"), "zoomIn"));
    await page.waitForFunction(width => window.editingCalls.filter(call => call.method === "ContextualActionsChangedAsync").at(-1).args[0]?.width > width, first.width);
    const zoomed = await page.evaluate(() => window.editingCalls.filter(call => call.method === "ContextualActionsChangedAsync").at(-1).args[0]);
    await page.mouse.move(20, 20);
    await page.mouse.down();
    await page.mouse.move(70, 50, { steps: 3 });
    await page.mouse.up();
    await page.waitForFunction(x => window.editingCalls.filter(call => call.method === "ContextualActionsChangedAsync").at(-1).args[0]?.x > x + 40, zoomed.x);
    const panned = await page.evaluate(() => window.editingCalls.filter(call => call.method === "ContextualActionsChangedAsync").at(-1).args[0]);
    const moving = await decision.locator('[joint-selector="body"]').boundingBox();
    await page.mouse.move(moving.x + moving.width / 2, moving.y + moving.height / 2);
    await page.mouse.down();
    await page.mouse.move(moving.x + moving.width / 2 + 30, moving.y + moving.height / 2 + 20, { steps: 3 });
    await page.waitForFunction(x => window.editingCalls.filter(call => call.method === "ContextualActionsChangedAsync").at(-1).args[0]?.x > x + 20, panned.x);
    await page.mouse.up();
    await page.waitForFunction(() => window.editingCalls.some(call => call.method === "EditAsync" && call.args[0].kind === "move"));
    assert.equal(await page.evaluate(state => window.dmnModule.executeDmnAppendAction(
      document.getElementById("editing-canvas"), "decision", 2, { ...state.guard, stateVersion: -1 }), first), false);
    assert.equal(await page.evaluate(() => window.dmnModule.executeDmnAppendAction(
      document.getElementById("editing-canvas"), "decision", 2, window.editingGuard)), true);
    await page.waitForFunction(() => window.editingCalls.some(call => call.method === "EditAsync" && call.args[0].kind === "append"));
    const edits = await page.evaluate(() => window.editingCalls.filter(call => call.method === "EditAsync" && call.args[0].kind === "append"));
    assert.equal(edits.length, 1);
    assert.equal(edits[0].args[0].source, "decision");
    await page.evaluate(() => { window.editingOptions.selectedKeys = ["decision", "input"]; window.refreshEditing(); });
    await page.waitForFunction(() => window.editingCalls.filter(call => call.method === "ContextualActionsChangedAsync").at(-1).args[0] === null);
    assert.equal(await page.evaluate(() => window.dmnModule.executeDmnAppendAction(
      document.getElementById("editing-canvas"), "decision", 2, window.editingGuard)), false);
    await page.evaluate(() => { window.editingOptions.selectedKeys = ["decision"]; window.refreshEditing(); });
    await page.waitForFunction(() => window.editingCalls.filter(call => call.method === "ContextualActionsChangedAsync").at(-1).args[0]?.key === "decision");
    await page.evaluate(() => window.refreshEditing(true));
    await page.waitForFunction(() => window.editingCalls.filter(call => call.method === "ContextualActionsChangedAsync").at(-1).args[0] === null);
    assert.equal(await page.evaluate(() => window.dmnModule.executeDmnAppendAction(
      document.getElementById("editing-canvas"), "decision", 2, window.editingGuard)), false);
  } finally { await page.close(); }
});

test("host menus synchronize selection, share guarded commands and retain standalone fallback", async () => {
  const page = await createEditingPage();
  try {
    await page.evaluate(() => {
      window.editingOptions.contextMenu = 1;
      window.holdSelection = true;
      window.refreshEditing();
    });
    const decision = page.locator('#editing-canvas [data-dmn-key="decision"]');
    await decision.click({ button: "right" });
    await page.waitForFunction(() => typeof window.releaseSelection === "function");
    assert.equal(await page.locator(".dmn-canvas-context-menu").count(), 0);
    assert.equal(await page.evaluate(() => window.editingCalls.filter(call => call.method === "ContextMenuRequestedAsync").length), 0);
    await page.evaluate(() => { window.holdSelection = false; window.releaseSelection(); });
    await page.waitForFunction(() => window.editingCalls.some(call => call.method === "ContextMenuRequestedAsync"));
    const request = await page.evaluate(() => window.editingCalls.filter(call => call.method === "ContextMenuRequestedAsync").at(-1).args[0]);
    assert.equal(request.key, "decision");
    assert.deepEqual(request.guard, await page.evaluate(() => window.editingGuard));
    assert.ok(request.commands.some(entry => entry.command === "rename" && !entry.disabled));
    assert.equal(await page.evaluate(state => window.dmnModule.executeDmnMenuAction(
      document.getElementById("editing-canvas"), state.key, "delete", { ...state.guard, stateVersion: -1 }), request), false);
    assert.equal(await page.evaluate(state => window.dmnModule.executeDmnMenuAction(
      document.getElementById("editing-canvas"), state.key, "rename", state.guard), request), true);
    await page.waitForFunction(() => window.editingCalls.some(call => call.method === "LabelEditRequestedAsync"));
    assert.equal(await page.evaluate(state => window.dmnModule.executeDmnMenuAction(
      document.getElementById("editing-canvas"), state.key, "not-offered", state.guard), request), false);
    await page.evaluate(() => window.dmnModule.executeDmnMenuAction(
      document.getElementById("editing-canvas"), "decision", "more", window.editingGuard));
    await page.waitForFunction(() => window.editingCalls.filter(call => call.method === "ContextMenuRequestedAsync").length === 2);
    await page.evaluate(() => { window.editingOptions.contextMenu = 0; window.refreshEditing(); });
    await decision.click({ button: "right" });
    assert.equal(await page.locator(".dmn-canvas-context-menu").count(), 1);
    await page.keyboard.press("Escape");
    await page.evaluate(() => { window.editingOptions.contextMenu = 2; window.refreshEditing(); });
    await decision.click({ button: "right" });
    assert.equal(await page.locator(".dmn-canvas-context-menu").count(), 0);
    await page.evaluate(() => { window.editingOptions.contextMenu = 1; window.refreshEditing(true); });
    await decision.click({ button: "right" });
    await page.waitForFunction(() => window.editingCalls.filter(call => call.method === "ContextMenuRequestedAsync").length === 3);
    const readOnly = await page.evaluate(() => window.editingCalls.filter(call => call.method === "ContextMenuRequestedAsync").at(-1).args[0]);
    assert.ok(readOnly.commands.find(entry => entry.command === "rename").disabled);
    assert.equal(readOnly.commands.find(entry => entry.command === "inspect").disabled, false);
  } finally { await page.close(); }
});

test("host menu placement and keyboard preserve property input and refresh dismissal guards", async () => {
  const page = await createEditingPage();
  try {
    await page.evaluate(() => {
      const host = document.getElementById("editing-canvas");
      const surface = host.parentElement;
      surface.style.position = "relative";
      const menu = document.createElement("div");
      menu.id = "host-menu";
      menu.className = "dmn-menu";
      menu.tabIndex = -1;
      menu.setAttribute("role", "menu");
      menu.innerHTML = '<button role="menuitem">Rename</button><button role="menuitem">Delete</button><input value="Name"><span id="shadow-editor"></span>';
      menu.querySelector("#shadow-editor").attachShadow({ mode: "open" }).innerHTML = '<input value="Fluent name">';
      surface.append(menu);
      window.menuDismissals = [];
      window.dmnModule.positionDmnContextMenu(host, menu, 10000, 10000, {
        async invokeMethodAsync(method, sequence, restoreFocus) { window.menuDismissals.push({ method, sequence, restoreFocus }); }
      }, 1);
    });
    const menu = page.locator("#host-menu");
    const box = await menu.boundingBox();
    const surface = await page.locator("#editing-canvas").locator("..").boundingBox();
    assert.ok(box.x + box.width <= surface.x + surface.width + 1);
    assert.ok(box.y + box.height <= surface.y + surface.height + 1);
    await page.keyboard.press("ArrowDown");
    assert.equal(await menu.locator("button").first().evaluate(element => element === document.activeElement), true);
    await page.keyboard.press("ArrowDown");
    assert.equal(await menu.locator("button").last().evaluate(element => element === document.activeElement), true);
    await menu.locator("input").first().focus();
    await page.keyboard.press("Home");
    assert.equal(await menu.locator("input").first().evaluate(element => element === document.activeElement), true);
    await page.keyboard.press("Shift+Tab");
    assert.equal(await menu.locator("button").last().evaluate(element => element === document.activeElement), true);
    assert.deepEqual(await page.evaluate(() => window.menuDismissals), []);
    const shadowInput = menu.locator("#shadow-editor input");
    await shadowInput.focus();
    await page.keyboard.press("Home");
    assert.equal(await shadowInput.evaluate(element => element.matches(":focus")), true);
    await page.evaluate(() => window.dmnModule.positionDmnContextMenu(
      document.getElementById("editing-canvas"), document.getElementById("host-menu"), 0, 0,
      null, 1));
    const repositioned = await menu.boundingBox();
    assert.ok(Math.abs(repositioned.x - surface.x - 4) <= 1);
    assert.ok(Math.abs(repositioned.y - surface.y - 4) <= 1);
    assert.equal(await shadowInput.evaluate(element => element.matches(":focus")), true);
    await page.keyboard.press("Escape");
    const dismissals = await page.evaluate(() => window.menuDismissals);
    assert.equal(dismissals.length, 1);
    assert.equal(dismissals[0].method, "ContextMenuDismissedAsync");
    assert.equal(dismissals[0].sequence, 1);
    assert.equal(dismissals[0].restoreFocus, true);
  } finally { await page.close(); }
});

test("host menu dismissals target only their own request and never re-wire a dismissed menu", async () => {
  const page = await createEditingPage();
  try {
    await page.evaluate(() => {
      const host = document.getElementById("editing-canvas");
      host.parentElement.style.position = "relative";
      const menu = document.createElement("div");
      menu.id = "host-menu";
      menu.tabIndex = -1;
      menu.innerHTML = '<input value="Name">';
      host.parentElement.append(menu);
      window.menuDismissals = [];
      window.menuReference = {
        async invokeMethodAsync(method, sequence, restoreFocus) { window.menuDismissals.push({ sequence, restoreFocus }); }
      };
      window.dmnModule.positionDmnContextMenu(host, menu, 10, 10, window.menuReference, 1);
      // An outside press schedules dismissal of request 1; a replacement request arrives before the timer.
      host.dispatchEvent(new PointerEvent("pointerdown", { bubbles: true }));
      window.dmnModule.positionDmnContextMenu(host, menu, 10, 10, window.menuReference, 2);
    });
    await page.waitForTimeout(20);
    assert.deepEqual(await page.evaluate(() => window.menuDismissals), []);

    await page.evaluate(() => {
      const host = document.getElementById("editing-canvas");
      host.dispatchEvent(new PointerEvent("pointerdown", { bubbles: true }));
    });
    await page.waitForFunction(() => window.menuDismissals.length === 1);
    await page.evaluate(() => {
      document.getElementById("editing-canvas").focus();
      window.dmnModule.positionDmnContextMenu(document.getElementById("editing-canvas"),
        document.getElementById("host-menu"), 10, 10, window.menuReference, 2);
    });
    assert.deepEqual(await page.evaluate(() => window.menuDismissals), [{ sequence: 2, restoreFocus: false }]);
    assert.equal(await page.locator("#host-menu").evaluate(element => element === document.activeElement), false);
  } finally { await page.close(); }
});

test("selection tools include shapes without append choices", async () => {
  const page = await createEditingPage();
  try {
    await page.evaluate(() => {
      window.editingView.shapes.push({ key: "note", kind: 6, name: "Note",
        bounds: { x: 620, y: 50, width: 120, height: 70 } });
      window.editingOptions.contextualActions = true;
      window.refreshEditing();
    });
    await page.locator('#editing-canvas [data-dmn-key="note"]').focus();
    await page.keyboard.press("Space");
    await page.waitForFunction(() => window.editingCalls.some(call => call.method === "ContextualActionsChangedAsync" && call.args[0]?.key === "note"));
    const state = await page.evaluate(() => window.editingCalls.filter(call => call.method === "ContextualActionsChangedAsync").at(-1).args[0]);
    assert.deepEqual(state.appendKinds, []);
  } finally { await page.close(); }
});

test("centered stencil creation, atomic append and pointer paste use current viewport geometry", async () => {
  const page = await createEditingPage();
  try {
    await page.evaluate(() => {
      window.editingOptions.armedTool = 1;
      window.refreshEditing();
    });
    const pointer = await page.evaluate(() => {
      const line = document.querySelector('#editing-canvas [data-dmn-key="decision"] [joint-selector="body"]');
      const point = new DOMPoint(300, -100).matrixTransform(line.getScreenCTM());
      return { x: point.x, y: point.y };
    });
    await page.mouse.click(pointer.x, pointer.y);
    await page.waitForFunction(() => window.editingCalls.some(call => call.method === "EditAsync" && call.args[0].kind === "create"));
    const created = await page.evaluate(() => window.editingCalls.find(call => call.method === "EditAsync" && call.args[0].kind === "create").args[0]);
    // The body's CTM includes the decision's 400,200 translation.
    assert.ok(Math.abs(created.x - 620) < 1, JSON.stringify(created));
    assert.ok(Math.abs(created.y - 70) < 1, JSON.stringify(created));
    await page.evaluate(() => { window.editingOptions.armedTool = null; window.refreshEditing(); });
    const decision = page.locator('#editing-canvas [data-dmn-key="decision"]');
    await decision.focus();
    await page.keyboard.press("Space");
    await page.keyboard.press("Shift+F10");
    await page.getByRole("menuitem", { name: "Append input data", exact: true }).click();
    await page.waitForFunction(() => window.editingCalls.some(call => call.method === "EditAsync" && call.args[0].kind === "append"));
    const appended = await page.evaluate(() => window.editingCalls.find(call => call.method === "EditAsync" && call.args[0].kind === "append").args[0]);
    assert.equal(appended.nodeKind, 2);
    assert.equal(appended.source, "decision");
    await decision.focus();
    await page.keyboard.press("Control+c");
    await page.waitForFunction(() => window.editingCalls.some(call => call.method === "EditAsync" && call.args[0].kind === "copy"));
    await page.mouse.move(pointer.x, pointer.y);
    await page.keyboard.press("Control+v");
    await page.waitForFunction(() => window.editingCalls.some(call => call.method === "EditAsync" && call.args[0].kind === "paste"));
    const pasted = await page.evaluate(() => window.editingCalls.find(call => call.method === "EditAsync" && call.args[0].kind === "paste").args[0]);
    assert.ok(Math.abs(pasted.x - (620 - 400)) < 1, JSON.stringify(pasted));
    assert.ok(Math.abs(pasted.y - (60 - 200)) < 1, JSON.stringify(pasted));
  } finally { await page.close(); }
});

test("Decision Service movement carries explicit members and splitter supports keyboard and pointer resizing", async () => {
  const page = await createEditingPage();
  try {
    await page.evaluate(() => {
      window.editingView.shapes = [
        { key: "service", kind: 5, name: "Service", bounds: { x: 100, y: 30, width: 520, height: 360 },
          outputDecisionKeys: ["output"], internalDecisionKeys: ["internal"],
          decisionServiceDividerWaypoints: [{ x: 100, y: 200 }, { x: 620, y: 200 }] },
        { key: "output", kind: 1, name: "Output", bounds: { x: 140, y: 80, width: 160, height: 60 } },
        { key: "internal", kind: 1, name: "Internal", bounds: { x: 140, y: 270, width: 160, height: 60 } },
      ];
      window.editingView.edges = [];
      window.refreshEditing();
    });
    const service = page.locator('#editing-canvas [data-dmn-key="service"]');
    await service.focus();
    await page.keyboard.press("Space");
    const splitter = page.locator('[data-dmn-handle="divider"][data-key="service"]');
    assert.equal(await splitter.getAttribute("role"), "separator");
    await splitter.focus();
    await page.keyboard.press("ArrowDown");
    await page.waitForFunction(() => window.editingCalls.some(call => call.method === "EditAsync" && call.args[0].kind === "divider"));
    assert.equal(await page.evaluate(() => window.editingCalls.find(call => call.method === "EditAsync" && call.args[0].kind === "divider").args[0].y), 210);
    await page.evaluate(() => window.refreshEditing());
    const box = await splitter.boundingBox();
    await page.mouse.move(box.x + box.width / 2, box.y + box.height / 2);
    await page.mouse.down();
    await page.mouse.move(box.x + box.width / 2, box.y + box.height / 2 + 300, { steps: 4 });
    await page.mouse.up();
    await page.waitForFunction(() => window.editingCalls.filter(call => call.method === "EditAsync" && call.args[0].kind === "divider").length === 2);
    assert.equal(await page.evaluate(() => window.editingCalls.filter(call => call.method === "EditAsync" && call.args[0].kind === "divider").at(-1).args[0].y), 260);
    await page.evaluate(() => window.refreshEditing());
    await service.focus();
    await page.keyboard.press("Shift+ArrowRight");
    await page.waitForFunction(() => window.editingCalls.some(call => call.method === "EditAsync" && call.args[0].kind === "move"));
    const move = await page.evaluate(() => window.editingCalls.find(call => call.method === "EditAsync" && call.args[0].kind === "move").args[0]);
    assert.deepEqual(move.keys, ["service"]);
    assert.equal(move.x, 10);
    await page.evaluate(() => window.refreshEditing());
    const before = await page.locator('#editing-canvas [data-dmn-key="output"]').boundingBox();
    const serviceBox = await service.boundingBox();
    await page.mouse.move(serviceBox.x + serviceBox.width / 2, serviceBox.y + 10);
    await page.mouse.down();
    await page.mouse.move(serviceBox.x + serviceBox.width / 2 + 25, serviceBox.y + 10, { steps: 4 });
    await page.waitForFunction(x => document.querySelector('#editing-canvas [data-dmn-key="output"]').getBoundingClientRect().x > x + 5, before.x);
    await page.mouse.up();
  } finally { await page.close(); }
});

test("full canvas supports selection sets, guarded group movement, resize, labels, connections and viewport", async () => {
  const page = await createEditingPage();
  try {
    const input = page.locator('#editing-canvas [data-dmn-key="input"]');
    const decision = page.locator('#editing-canvas [data-dmn-key="decision"]');
    await input.click();
    await page.keyboard.down("Control");
    await decision.click();
    await page.keyboard.up("Control");
    await page.waitForFunction(() => window.editingOptions.selectedKeys.length === 2);
    const before = await input.boundingBox();
    await page.mouse.move(before.x + 30, before.y + 20);
    await page.mouse.down();
    await page.mouse.move(before.x + 60, before.y + 40, { steps: 4 });
    await page.mouse.up();
    await page.waitForFunction(() => window.editingCalls.some(call => call.method === "EditAsync" && call.args[0].kind === "move"));
    const move = await page.evaluate(() => window.editingCalls.find(call => call.method === "EditAsync" && call.args[0].kind === "move"));
    assert.deepEqual(move.args[0].keys.sort(), ["decision", "input"]);
    assert.equal(move.args[1].stateVersion, 3, "selection completed before the move guard was captured");
    assert.ok(Number.isFinite(move.args[0].x));

    await decision.click();
    assert.equal(await page.locator('[data-dmn-handle="resize"][data-key="decision"]').count(), 0, "decisions keep their notation size");
    await addService(page);
    await page.locator('#editing-canvas [data-dmn-key="service"]').focus();
    await page.keyboard.press("Space");
    await page.waitForFunction(() => window.editingOptions.selectedKeys.includes("service"));
    assert.equal(await page.locator('#editing-canvas .dmn-resize-tool[data-key="service"]').count(), 8, "BPMN-style resize tool");
    const resize = page.locator('[data-dmn-handle="resize"][data-key="service"][data-anchor="se"]');
    await resize.focus();
    await page.keyboard.press("ArrowRight");
    await page.waitForFunction(() => window.editingCalls.some(call => call.method === "EditAsync" && call.args[0].kind === "resize"));
    const resized = await page.evaluate(() => window.editingCalls.find(call => call.method === "EditAsync" && call.args[0].kind === "resize").args[0]);
    assert.deepEqual(resized.keys, ["service"]);
    await decision.click();
    await page.keyboard.press("F2");
    await page.waitForFunction(() => window.editingCalls.some(call => call.method === "LabelEditRequestedAsync"));
    const labelEdit = await page.evaluate(() => window.editingCalls.find(call => call.method === "LabelEditRequestedAsync").args[0]);
    assert.equal(labelEdit.key, "decision");
    assert.equal(labelEdit.elementKind, 0);
    assert.equal(labelEdit.textAlign, "center");
    assert.equal("multiline" in labelEdit, false, "every label takes Shift+Enter line breaks, as in BPMN");
    const drawn = await page.locator('#editing-canvas [data-dmn-key="decision"] [joint-selector="label"]').boundingBox();
    assert.ok(labelEdit.width >= 80 * labelEdit.scale - 0.01 && labelEdit.height > 0, "the editor box is measured from the drawn label");
    assert.ok(Math.abs(labelEdit.width - Math.max(drawn.width, 80 * labelEdit.scale)) < 1, "the editor is as wide as the drawn text, as in BPMN");
    assert.ok(Math.abs(labelEdit.left + labelEdit.width / 2 - (drawn.x + drawn.width / 2)) < 1, "the editor is centred on the drawn text");
    assert.equal(await page.locator('#editing-canvas input, #editing-canvas textarea').count(), 0, "the editor is a Blazor overlay, not a canvas input");
    await page.locator('#editing-canvas [data-dmn-key="decision"]').dblclick();
    await page.waitForFunction(() => window.editingCalls.filter(call => call.method === "LabelEditRequestedAsync").length >= 2);

    await input.click();
    await input.focus();
    await page.keyboard.press("c");
    await decision.click();
    await page.waitForFunction(() => window.editingCalls.some(call => call.method === "EditAsync" && call.args[0].kind === "connect"));
    const connection = await page.evaluate(() => window.editingCalls.find(call => call.method === "EditAsync" && call.args[0].kind === "connect"));
    assert.equal(connection.args[0].source, "input");
    assert.equal(connection.args[0].target, "decision");
    assert.equal(connection.args[0].points.length, 2);

    const layers = page.locator("#editing-canvas .joint-layers");
    const original = await layers.getAttribute("transform");
    await page.evaluate(() => window.dmnModule.executeDmnViewportCommand(document.getElementById("editing-canvas"), "zoomIn"));
    assert.notEqual(await layers.getAttribute("transform"), original);
    const zoomed = await layers.getAttribute("transform");
    await page.evaluate(() => window.refreshEditing());
    assert.equal(await layers.getAttribute("transform"), zoomed, "an authoritative update keeps the user's viewport");
    await page.evaluate(() => window.dmnModule.executeDmnViewportCommand(document.getElementById("editing-canvas"), "reset"));
    assert.match(await layers.getAttribute("transform"), /^matrix\(1,0,0,1,/);
  } finally { await page.close(); }
});

test("full canvas placement, keyboard clipboard, segment drag, read-only and disposal remain isolated", async () => {
  const page = await createEditingPage();
  try {
    await page.evaluate(() => { window.editingView.edges[0].label = "uses"; window.editingOptions.armedTool = 1; window.refreshEditing(); });
    await page.locator("#editing-canvas").focus();
    await page.keyboard.press("Enter");
    await page.waitForFunction(() => window.editingCalls.some(call => call.method === "EditAsync" && call.args[0].kind === "create"));
    await page.evaluate(() => { window.editingOptions.armedTool = null; window.refreshEditing(); });
    await page.locator('#editing-canvas [data-dmn-key="decision"]').click();
    await page.keyboard.press("Control+c");
    await page.keyboard.press("Control+v");
    await page.waitForFunction(() => window.editingCalls.some(call => call.method === "EditAsync" && call.args[0].kind === "paste"));
    await page.locator('#editing-canvas [data-dmn-key="edge"]').focus();
    await page.keyboard.press("Space");
    await page.waitForFunction(() => window.editingOptions.selectedKeys[0] === "edge");
    const outline = await page.evaluate(() => {
      const view = document.querySelector('#editing-canvas [data-dmn-key="edge"]');
      const highlight = view.querySelector(".joint-highlight-mask");
      const mask = highlight === null ? null : document.getElementById(highlight.getAttribute("mask").replace(/^url\(#|\)$/g, ""));
      const [outer, inner] = mask === null ? [] : mask.children;
      return {
        inView: highlight !== null,
        linecap: outer?.getAttribute("stroke-linecap"),
        linejoin: outer?.getAttribute("stroke-linejoin"),
        dashed: outer?.hasAttribute("stroke-dasharray"),
        gap: inner === undefined ? 0 : (Number(inner.getAttribute("stroke-width")) - Number(view.querySelector('[joint-selector="line"]').getAttribute("stroke-width"))) / 2,
      };
    });
    assert.deepEqual(outline, { inView: true, linecap: "round", linejoin: "round", dashed: false, gap: 4 }, "a selected connector gets BPMN's closed rounded outline");
    assert.equal(await page.locator('[data-dmn-handle="waypoint"], [data-dmn-handle="segment"]').count(), 0, "BPMN-style edges show no drag points");
    assert.equal(await page.locator('[data-dmn-handle="reconnect"][data-key="edge"]').count(), 2);
    assert.equal(await page.locator('[data-dmn-handle="label"][data-key="edge"]').count(), 0, "connector labels are dragged directly, as in BPMN");
    assert.equal(await page.locator('[data-dmn-handle="reconnect"][data-key="edge"]').first().evaluate(node => getComputedStyle(node).fill), "none", "end handles are invisible");
    await page.keyboard.press("Shift+ArrowRight");
    await page.waitForFunction(() => window.editingCalls.some(call => call.method === "EditAsync" && call.args[0].kind === "label"));
    const labelBox = await page.locator('#editing-canvas [data-dmn-edge-label] .dmn-label__hit').boundingBox();
    assert.ok(labelBox !== null);
    const labelsBefore = await page.evaluate(() => window.editingCalls.filter(call => call.method === "EditAsync" && call.args[0].kind === "label").length);
    await page.mouse.move(labelBox.x + labelBox.width / 2, labelBox.y + labelBox.height / 2);
    await page.mouse.down();
    await page.mouse.move(labelBox.x + labelBox.width / 2 + 20, labelBox.y + labelBox.height / 2 + 10, { steps: 4 });
    await page.mouse.up();
    await page.waitForFunction(count => window.editingCalls.filter(call => call.method === "EditAsync" && call.args[0].kind === "label").length > count, labelsBefore);
    const remove = page.locator('[data-dmn-handle="remove"][data-key="edge"]');
    assert.equal(await remove.count(), 1, "a selected connector offers BPMN's delete button");
    await remove.focus();
    await page.keyboard.press("Enter");
    await page.waitForFunction(() => window.editingCalls.some(call => call.method === "EditAsync" && call.args[0].kind === "delete" && call.args[0].keys[0] === "edge"));
    const press = await page.evaluate(() => {
      const line = document.querySelector('#editing-canvas [data-dmn-key="edge"] [joint-selector="line"]');
      const point = line.getPointAtLength(line.getTotalLength() * 0.2);
      const screen = new DOMPoint(point.x, point.y).matrixTransform(line.getScreenCTM());
      return { x: screen.x, y: screen.y };
    });
    await page.mouse.move(press.x, press.y);
    await page.mouse.down();
    await page.mouse.move(press.x, press.y + 15, { steps: 3 });
    await page.mouse.move(press.x, press.y + 30, { steps: 3 });
    await page.mouse.up();
    await page.waitForFunction(() => window.editingCalls.some(call => call.method === "EditAsync" && call.args[0].kind === "waypoints"));
    const dragged = await page.evaluate(() => window.editingCalls.find(call => call.method === "EditAsync" && call.args[0].kind === "waypoints").args[0]);
    assert.equal(dragged.points[0].x, 190, "the route keeps its start on the shape");
    assert.ok(dragged.points.length >= 3);
    const count = await page.evaluate(() => window.editingCalls.filter(call => call.method === "EditAsync").length);
    await page.evaluate(() => window.refreshEditing(true));
    assert.equal(await page.locator('[data-dmn-handle="resize"]').count(), 0);
    await page.locator("#editing-canvas").focus();
    await page.keyboard.press("Shift+F10");
    assert.equal(await page.locator('#editing-canvas [data-dmn-command="paste"]').isDisabled(), true);
    await page.keyboard.press("Escape");
    await page.locator("#editing-canvas").focus();
    await page.keyboard.press("Control+v");
    assert.equal(await page.evaluate(() => window.editingCalls.filter(call => call.method === "EditAsync").length), count,
      "read-only keyboard must not dispatch mutations");
    await page.evaluate(() => window.dmnModule.disposeDmnJointDiagram(document.getElementById("editing-canvas")));
    assert.equal(await page.locator("#editing-canvas .dmn-joint-paper, .dmn-canvas-context-menu").count(), 0);
  } finally { await page.close(); }
});

test("full canvas previews pointer resize, rolls rejected edits back and cancels delayed gestures", async () => {
  const page = await createEditingPage();
  try {
    const decision = page.locator('#editing-canvas [data-dmn-key="decision"]');
    await addService(page);
    const service = page.locator('#editing-canvas [data-dmn-key="service"]');
    await service.focus();
    await page.keyboard.press("Space");
    await page.waitForFunction(() => window.editingOptions.selectedKeys.includes("service"));
    await page.evaluate(() => { window.rejectEditing = true; });
    const path = service.locator('[joint-selector="body"]');
    const original = await path.getAttribute("d");
    const handle = await page.locator('[data-dmn-handle="resize"][data-key="service"][data-anchor="se"]').boundingBox();
    await page.mouse.move(handle.x + handle.width / 2, handle.y + handle.height / 2);
    await page.mouse.down();
    await page.mouse.move(handle.x + 45, handle.y + 35, { steps: 3 });
    assert.notEqual(await path.getAttribute("d"), original, "actual outline resizes during preview");
    await page.mouse.up();
    await page.waitForFunction(() => window.editingCalls.some(call => call.method === "EditAsync" && call.args[0].kind === "resize"));
    await page.waitForFunction(expected => document.querySelector('#editing-canvas [data-dmn-key="service"] [joint-selector="body"]').getAttribute("d") === expected, original);
    assert.match(await page.locator(".dmn-canvas-status").textContent(), /rejected/i);

    await page.evaluate(() => { window.rejectEditing = false; window.holdSelection = true; });
    const box = await decision.boundingBox();
    await page.mouse.move(box.x + 30, box.y + 20);
    await page.mouse.down();
    await page.mouse.move(box.x + 70, box.y + 50);
    await page.mouse.up();
    await page.keyboard.press("Escape");
    await page.evaluate(() => { window.releaseSelection(); });
    await page.waitForTimeout(100);
    assert.equal(await page.evaluate(() => window.editingCalls.filter(call => call.method === "EditAsync" && call.args[0].kind === "move").length), 0);
    assert.equal(await decision.getAttribute("transform"), "translate(400,200)");
  } finally { await page.close(); }
});

test("full canvas zoomed stencil drag/drop and keyboard reconnection send explicit geometry", async () => {
  const page = await createEditingPage();
  try {
    await page.evaluate(() => {
      const stencil = document.createElement("button");
      stencil.id = "test-stencil"; stencil.draggable = true; stencil.textContent = "Decision stencil";
      stencil.dataset.dmnStencil = "1";
      stencil.style.cssText = "position:fixed;left:0;top:700px";
      document.getElementById("editing-canvas").parentElement.append(stencil);
    });
    await page.evaluate(() => window.dmnModule.executeDmnViewportCommand(document.getElementById("editing-canvas"), "zoomIn"));
    const expected = await page.locator("#editing-canvas").evaluate(host => {
      const box = host.getBoundingClientRect();
      const point = new DOMPoint(box.x + 700, box.y + 350).matrixTransform(host.querySelector(".joint-layers").getScreenCTM().inverse());
      return { x: point.x, y: point.y };
    });
    await page.locator("#test-stencil").dragTo(page.locator("#editing-canvas"), { targetPosition: { x: 700, y: 350 } });
    await page.waitForFunction(() => window.editingCalls.some(call => call.method === "EditAsync" && call.args[0].kind === "create"));
    const create = await page.evaluate(() => window.editingCalls.find(call => call.method === "EditAsync" && call.args[0].kind === "create").args[0]);
    assert.ok(Math.abs(create.x - (expected.x - 80)) < 2, JSON.stringify({ create, expected }));
    assert.ok(Math.abs(create.y - (expected.y - 30)) < 2, JSON.stringify({ create, expected }));
    await page.evaluate(() => {
      window.editingOptions.armedTool = null;
      window.editingView.shapes.push({ key: "replacement", kind: 2, name: "Replacement",
        bounds: { x: 650, y: 50, width: 140, height: 70 }, isSelected: false });
      window.refreshEditing();
    });
    await page.locator('#editing-canvas [data-dmn-key="edge"]').focus();
    await page.keyboard.press("Space");
    await page.locator('[data-dmn-handle="reconnect"][data-index="0"]').focus();
    await page.keyboard.press("Enter");
    await page.locator('#editing-canvas [data-dmn-key="replacement"]').focus();
    await page.keyboard.press("Enter");
    await page.waitForFunction(() => window.editingCalls.some(call => call.method === "EditAsync" && call.args[0].kind === "reconnect"));
    const reconnect = await page.evaluate(() => window.editingCalls.find(call => call.method === "EditAsync" && call.args[0].kind === "reconnect").args[0]);
    assert.equal(reconnect.source, "replacement");
    assert.equal(reconnect.target, "decision");
    assert.deepEqual(reconnect.points[0], { x: 650, y: 85, originalIndex: 0 }, "the new end sits on the source outline");
    assert.deepEqual(reconnect.points[1], { x: 300, y: 85, originalIndex: 1 });
    assert.equal(reconnect.points[2].x, 400);
  } finally { await page.close(); }
});

test("full canvas keyboard edits wait for the pending selection guard", async () => {
  const page = await createEditingPage();
  try {
    await page.evaluate(() => { window.holdSelection = true; });
    await page.locator('#editing-canvas [data-dmn-key="decision"]').click();
    await page.keyboard.press("Shift+ArrowRight");
    assert.equal(await page.evaluate(() => window.editingCalls.filter(call => call.method === "EditAsync").length), 0);
    await page.evaluate(() => window.releaseSelection());
    await page.waitForFunction(() => window.editingCalls.some(call => call.method === "EditAsync" && call.args[0].kind === "move"));
    const move = await page.evaluate(() => window.editingCalls.find(call => call.method === "EditAsync" && call.args[0].kind === "move"));
    assert.equal(move.args[1].stateVersion, 2);
    assert.deepEqual(move.args[0].keys, ["decision"]);
  } finally { await page.close(); }
});

test("authoritative updates keep unchanged and updated cells as the same SVG instances", async () => {
  const page = await createEditingPage();
  try {
    await page.evaluate(() => {
      const element = key => document.querySelector(`#editing-canvas [data-dmn-key="${key}"]`);
      window.before = { input: element("input"), decision: element("decision"), edge: element("edge"),
        body: element("decision").querySelector(".dmn-shape__body") };
      window.mutations = 0;
      new MutationObserver(records => { window.mutations += records.filter(record =>
        record.target.closest?.('[data-dmn-key="decision"]')).length; })
        .observe(document.getElementById("editing-canvas"), { subtree: true, childList: true, attributes: true });
      window.refreshEditing();
    });
    await page.waitForTimeout(50);
    assert.equal(await page.evaluate(() => window.mutations), 0, "an equal projection leaves the DOM untouched");
    await page.evaluate(() => {
      window.editingView.shapes[0].bounds = { x: 80, y: 60, width: 140, height: 70 };
      window.editingView.edges[0].waypoints[0] = { x: 220, y: 95 };
      window.refreshEditing();
    });
    const identity = await page.evaluate(() => {
      const element = key => document.querySelector(`#editing-canvas [data-dmn-key="${key}"]`);
      return { input: element("input") === window.before.input, decision: element("decision") === window.before.decision,
        edge: element("edge") === window.before.edge, body: element("decision").querySelector(".dmn-shape__body") === window.before.body,
        transform: element("input").getAttribute("transform") };
    });
    assert.deepEqual(identity, { input: true, decision: true, edge: true, body: true, transform: "translate(80,60)" });
    assert.equal(await page.evaluate(() => window.mutations), 0, "moving another shape does not touch the decision");
  } finally { await page.close(); }
});

test("view patches move only changed cells and are refused for a stale revision", async () => {
  const page = await createEditingPage();
  try {
    const result = await page.evaluate(() => {
      const host = document.getElementById("editing-canvas");
      const element = key => host.querySelector(`[data-dmn-key="${key}"]`);
      const decision = element("decision");
      const moved = { ...window.editingView.shapes[0], bounds: { x: 90, y: 70, width: 140, height: 70 } };
      const patch = (baseRevision, revision, x) => window.dmnModule.patchDmnJointDiagram(host,
        { baseRevision, revision, ...window.editingView, shapes: [{ ...moved, bounds: { ...moved.bounds, x } }], edges: [] },
        window.editingGuard, false, window.editingOptions);
      const accepted = patch(0, 1, 90);
      const stale = patch(0, 2, 300);
      return { accepted, stale, transform: element("input").getAttribute("transform"), decision: element("decision") === decision };
    });
    assert.deepEqual(result, { accepted: true, stale: false, transform: "translate(90,70)", decision: true });
  } finally { await page.close(); }
});

test("large diagrams cull far cells but mount focused ones, and small diagrams stay fully mounted", async () => {
  const page = await createEditingPage();
  try {
    await page.evaluate(() => {
      window.editingView.edges = [];
      window.editingView.shapes = Array.from({ length: 400 }, (_, index) => ({ key: `s${index}`, kind: 1, name: `S${index}`,
        bounds: { x: (index % 20) * 400, y: Math.floor(index / 20) * 300, width: 140, height: 70 }, isSelected: false }));
      window.refreshEditing();
    });
    const mounted = () => page.evaluate(() => [...document.querySelectorAll("#editing-canvas [data-dmn-key]")]
      .map(element => element.getAttribute("data-dmn-key")));
    const culled = await mounted();
    assert.ok(culled.includes("s0"), "cells near the visible area are mounted");
    assert.ok(!culled.includes("s399") && culled.length < 400, `far cells are culled (${culled.length} mounted)`);
    await page.locator('#editing-canvas [data-dmn-key="s0"]').focus();
    await page.keyboard.press("End");
    const last = page.locator('#editing-canvas [data-dmn-key="s399"]');
    assert.equal(await last.getAttribute("role"), "graphics-symbol");
    assert.equal(await last.getAttribute("aria-label"), "Decision: S399");
    assert.equal(await page.evaluate(() => document.activeElement?.getAttribute("data-dmn-key")), "s399",
      "roving focus mounts a culled item before focusing it");
    await page.waitForTimeout(100);
    assert.ok((await mounted()).includes("s399"), "the focused item stays mounted");
    await page.evaluate(() => {
      window.editingView.shapes = window.editingView.shapes.slice(0, 2).concat(window.editingView.shapes.slice(398));
      window.editingOptions.strings = { "Diagram.Decision": "Entscheidung" };
      window.refreshEditing();
    });
    assert.deepEqual((await mounted()).sort(), ["s0", "s1", "s398", "s399"], "small diagrams are never culled");
    assert.equal(await last.getAttribute("aria-label"), "Entscheidung: S399");
  } finally { await page.close(); }
});

test("hovering a shape offers a connect affordance that drags out a requirement", async () => {
  const page = await createEditingPage();
  try {
    const input = page.locator('#editing-canvas [data-dmn-key="input"]');
    const box = await input.boundingBox();
    await page.mouse.move(box.x + box.width / 2, box.y + box.height / 2);
    const affordance = page.locator('#editing-canvas .dmn-connect-tool.dmn-connect-handle[data-key="input"]');
    await affordance.waitFor();
    assert.deepEqual(await page.evaluate(() => window.editingCalls.filter(call => call.method !== "ViewportChangedAsync").map(call => call.method)), [], "hover never selects");
    const handle = await affordance.boundingBox();
    const target = await page.locator('#editing-canvas [data-dmn-key="decision"]').boundingBox();
    await page.mouse.move(handle.x + handle.width / 2, handle.y + handle.height / 2);
    await page.mouse.down();
    await page.mouse.move(target.x + target.width / 2, target.y + target.height / 2, { steps: 6 });
    assert.equal(await page.locator("#editing-canvas .dmn-connect-preview").isVisible(), true, "provisional requirement while dragging");
    await page.mouse.up();
    await page.waitForFunction(() => window.editingCalls.some(call => call.method === "EditAsync" && call.args[0].kind === "connect"));
    const connect = await page.evaluate(() => window.editingCalls.find(call => call.method === "EditAsync" && call.args[0].kind === "connect").args[0]);
    assert.equal(connect.source, "input");
    assert.equal(connect.target, "decision");
    assert.equal(await page.locator("#editing-canvas .dmn-connect-preview").isVisible(), false);
    await page.mouse.move(5, 5);
    await affordance.waitFor({ state: "detached" });
  } finally { await page.close(); }
});

test("shape drags release on pointerup outside the canvas, pointercancel and lost capture", async () => {
  const page = await createEditingPage();
  try {
    const input = page.locator('#editing-canvas [data-dmn-key="input"]');
    const moves = () => page.evaluate(() => window.editingCalls.filter(call => call.method === "EditAsync" && call.args[0].kind === "move").length);
    let box = await input.boundingBox();
    await page.mouse.move(box.x + 30, box.y + 20);
    await page.mouse.down();
    await page.mouse.move(box.x + 80, box.y + 60, { steps: 4 });
    await page.evaluate(() => window.dispatchEvent(new PointerEvent("pointerup", { pointerId: 1, pointerType: "mouse", bubbles: true })));
    await page.waitForFunction(() => window.editingCalls.some(call => call.method === "EditAsync" && call.args[0].kind === "move"));
    await page.mouse.up();
    const transform = await input.getAttribute("transform");
    await page.mouse.move(box.x + 300, box.y + 300, { steps: 4 });
    assert.equal(await input.getAttribute("transform"), transform, "released drag stops following the pointer");
    assert.equal(await moves(), 1);

    await page.evaluate(() => window.refreshEditing());
    box = await input.boundingBox();
    await page.mouse.move(box.x + 30, box.y + 20);
    await page.mouse.down();
    await page.mouse.move(box.x + 70, box.y + 50, { steps: 4 });
    await page.evaluate(() => window.dispatchEvent(new PointerEvent("pointercancel", { pointerId: 1, pointerType: "mouse", bubbles: true })));
    await page.mouse.move(box.x + 200, box.y + 200, { steps: 4 });
    await page.mouse.up();
    assert.equal(await input.getAttribute("transform"), "translate(50,50)", "cancelled drag restores the shape");
    assert.equal(await moves(), 1);

    await page.mouse.move(box.x + 30, box.y + 20);
    await page.mouse.down();
    await page.mouse.move(box.x + 70, box.y + 50, { steps: 4 });
    await page.evaluate(() => document.getElementById("editing-canvas").dispatchEvent(
      new PointerEvent("lostpointercapture", { pointerId: 1, pointerType: "mouse", bubbles: true })));
    await page.mouse.move(box.x + 200, box.y + 200, { steps: 4 });
    await page.mouse.up();
    assert.equal(await input.getAttribute("transform"), "translate(50,50)", "lost capture abandons the drag");
    assert.equal(await moves(), 1);

    const layers = page.locator("#editing-canvas .joint-layers");
    const original = await layers.getAttribute("transform");
    await page.mouse.move(700, 80);
    await page.mouse.down();
    await page.mouse.move(650, 60, { steps: 3 });
    await page.mouse.move(950, 700, { steps: 3 });
    await page.mouse.up();
    const panned = await layers.getAttribute("transform");
    assert.notEqual(panned, original, "blank drag pans");
    await page.mouse.move(400, 400, { steps: 3 });
    assert.equal(await layers.getAttribute("transform"), panned, "pan released after pointerup outside the canvas");
  } finally { await page.close(); }
});

test("requirement ends stay on shape outlines while dragging", async () => {
  const page = await createEditingPage();
  try {
    const input = page.locator('#editing-canvas [data-dmn-key="input"]');
    const box = await input.boundingBox();
    await page.mouse.move(box.x + 30, box.y + 20);
    await page.mouse.down();
    await page.mouse.move(box.x + 30, box.y + 260, { steps: 6 });
    await page.evaluate(() => new Promise(resolve => requestAnimationFrame(() => requestAnimationFrame(resolve))));
    const ends = await page.evaluate(() => {
      const line = document.querySelector('#editing-canvas [data-dmn-key="edge"] .dmn-edge__line');
      const length = line.getTotalLength();
      const first = line.getPointAtLength(0);
      const last = line.getPointAtLength(length);
      const shapeBox = key => {
        const match = /translate\(([-\d.]+),([-\d.]+)\)/.exec(document.querySelector(`#editing-canvas [data-dmn-key="${key}"]`).getAttribute("transform"));
        const body = document.querySelector(`#editing-canvas [data-dmn-key="${key}"] .dmn-shape__body`);
        const own = body.getBBox();
        return { x: Number(match[1]) + own.x, y: Number(match[2]) + own.y, width: own.width, height: own.height };
      };
      return { first: { x: first.x, y: first.y }, last: { x: last.x, y: last.y }, input: shapeBox("input"), decision: shapeBox("decision") };
    });
    const onBoundary = (point, bounds) => {
      const inside = point.x >= bounds.x - 1 && point.x <= bounds.x + bounds.width + 1 && point.y >= bounds.y - 1 && point.y <= bounds.y + bounds.height + 1;
      const edge = Math.min(Math.abs(point.x - bounds.x), Math.abs(point.x - bounds.x - bounds.width),
        Math.abs(point.y - bounds.y), Math.abs(point.y - bounds.y - bounds.height));
      return inside && edge <= 25;
    };
    assert.ok(onBoundary(ends.first, ends.input), `source end ${JSON.stringify(ends.first)} on moved input ${JSON.stringify(ends.input)}`);
    assert.notEqual(ends.input.y, 50, "the input moved during the drag");
    assert.ok(onBoundary(ends.last, ends.decision), `target end ${JSON.stringify(ends.last)} on decision ${JSON.stringify(ends.decision)}`);
    await page.mouse.up();
    await page.waitForFunction(() => window.editingCalls.some(call => call.method === "EditAsync" && call.args[0].kind === "move"));
    const move = await page.evaluate(() => window.editingCalls.find(call => call.method === "EditAsync" && call.args[0].kind === "move").args[0]);
    assert.equal(move.edges?.[0]?.key, "edge", "the move commits the re-anchored requirement ends");
  } finally { await page.close(); }
});
test("wheel zoom keeps the pointer anchored and fit brings all content into view", async () => {
  const page = await createEditingPage();
  try {
    await page.evaluate(() => {
      window.viewportReports = [];
      const original = window.editingCalls.push.bind(window.editingCalls);
      window.editingCalls.push = call => { if (call.method === "ViewportChangedAsync") window.viewportReports.push(call.args[0]); return original(call); };
    });
    const layers = page.locator("#editing-canvas .joint-layers");
    const scale = async () => Number((await layers.getAttribute("transform")).match(/^matrix\(([^,]+)/)[1]);
    const host = await page.locator("#editing-canvas").boundingBox();
    const anchor = { x: host.x + 300, y: host.y + 200 };
    const local = () => page.evaluate(({ x, y }) => {
      const point = new DOMPoint(x, y).matrixTransform(document.querySelector("#editing-canvas .joint-layers").getScreenCTM().inverse());
      return { x: point.x, y: point.y };
    }, anchor);
    const before = await local();
    await page.mouse.move(anchor.x, anchor.y);
    await page.keyboard.down("Control");
    await page.mouse.wheel(0, -200);
    await page.keyboard.up("Control");
    await page.waitForFunction(() => /^matrix\((?!1,)/.test(document.querySelector("#editing-canvas .joint-layers").getAttribute("transform")));
    assert.ok(await scale() > 1, "Ctrl+wheel up zooms in");
    const after = await local();
    assert.ok(Math.abs(after.x - before.x) < 2 && Math.abs(after.y - before.y) < 2, "the point under the pointer stays put");
    await page.waitForFunction(() => window.viewportReports.length > 0);
    assert.ok(await page.evaluate(() => window.viewportReports.at(-1)) > 1);

    await page.evaluate(() => window.dmnModule.executeDmnViewportCommand(document.getElementById("editing-canvas"), "fitToContent"));
    const bounds = await page.evaluate(() => {
      const host = document.getElementById("editing-canvas").getBoundingClientRect();
      return [...document.querySelectorAll("#editing-canvas [data-dmn-type='shape']")].every(element => {
        const box = element.getBoundingClientRect();
        return box.left >= host.left && box.top >= host.top && box.right <= host.right && box.bottom <= host.bottom;
      });
    });
    assert.equal(bounds, true);
  } finally { await page.close(); }
});

test("decision logic uses filled font outlines in light, dark and forced colors", async () => {
  const page = await createEditingPage();
  try {
    await page.evaluate(() => {
      window.editingView.shapes[1].logicKind = 1;
      window.refreshEditing();
    });
    const shape = page.locator('#editing-canvas [data-dmn-key="decision"]');
    const marker = shape.locator(".dmn-shape__logic");
    const pathOf = (id) => iconManifest.icons.find(icon => icon.iconId === id).pathData;
    assert.equal(await marker.getAttribute("d"), pathOf("decision-table"));

    const readPaint = () => shape.evaluate(element => ({
      foreground: getComputedStyle(element.querySelector(".dmn-shape__body")).stroke,
      fill: getComputedStyle(element.querySelector(".dmn-shape__logic")).fill,
      stroke: getComputedStyle(element.querySelector(".dmn-shape__logic")).stroke,
    }));
    await page.emulateMedia({ colorScheme: "light" });
    const light = await readPaint();
    assert.equal(light.fill, light.foreground);
    assert.equal(light.stroke, "none");

    await page.emulateMedia({ colorScheme: "dark" });
    const dark = await readPaint();
    assert.equal(dark.fill, dark.foreground);
    assert.notEqual(dark.fill, light.fill);
    assert.equal(dark.stroke, "none");

    await page.evaluate(() => {
      window.editingView.shapes[1].logicKind = 2;
      window.refreshEditing();
    });
    await page.emulateMedia({ forcedColors: "active" });
    const forced = await readPaint();
    assert.equal(await marker.getAttribute("d"), pathOf("literal-expression"));
    assert.equal(forced.fill, (await readColors(page)).canvasText);
    assert.equal(forced.stroke, "none");
  } finally { await page.close(); }
});

test("decisions with decision logic request drill-down from the glyph, the context menu and Ctrl+Enter", async () => {
  const page = await createEditingPage();
  try {
    await page.evaluate(() => {
      window.editingView.shapes[1].logicKind = 1;
      window.editingOptions.drillDown = true;
      window.refreshEditing();
    });
    const drills = () => page.evaluate(() => window.editingCalls.filter(call => call.method === "DrillDownAsync").map(call => call.args[0]));
    const glyph = page.locator('#editing-canvas [data-dmn-key="decision"] .dmn-drill-down');
    await glyph.waitFor();
    assert.equal(await page.locator('#editing-canvas [data-dmn-key="input"] .dmn-drill-down').isVisible(), false);
    await glyph.click();
    await page.waitForFunction(() => window.editingCalls.some(call => call.method === "DrillDownAsync"));
    await page.locator('#editing-canvas [data-dmn-key="decision"]').dblclick();
    await page.waitForFunction(() => window.editingCalls.some(call => call.method === "LabelEditRequestedAsync"));
    assert.equal(await page.evaluate(() => window.editingCalls.filter(call => call.method === "DrillDownAsync").length), 1, "double-click edits the label like BPMN");
    await page.locator('#editing-canvas [data-dmn-key="decision"]').focus();
    await page.keyboard.press("Shift+F10");
    await page.locator('#editing-canvas [data-dmn-command="drillDown"]').click();
    await page.waitForFunction(() => window.editingCalls.filter(call => call.method === "DrillDownAsync").length >= 2);
    await page.locator('#editing-canvas [data-dmn-key="decision"]').focus();
    await page.keyboard.press("Control+Enter");
    await page.waitForFunction(() => window.editingCalls.filter(call => call.method === "DrillDownAsync").length >= 3);
    assert.deepEqual(await drills(), ["decision", "decision", "decision"]);
    assert.equal(await page.evaluate(() => window.editingCalls.some(call => call.method === "EditAsync")), false, "drill-down never edits");

    await page.evaluate(() => { window.editingOptions.drillDown = false; window.refreshEditing(); });
    assert.equal(await glyph.isVisible(), false, "no affordance without a drill-down handler");
  } finally { await page.close(); }
});

test("full canvas instances keep shortcuts and disposal isolated", async () => {
  const page = await createEditingPage();
  try {
    await page.evaluate(() => {
      const host = document.createElement("div");
      host.id = "second-canvas"; host.className = "dmn-joint-diagram";
      document.body.append(host);
      window.secondCalls = [];
      window.dmnModule.mountDmnJointDiagram(host, structuredClone(window.editingView),
        { sourceIdentity: "second", generation: "two", revision: 1 }, false, {
          async invokeMethodAsync(method, ...args) {
            window.secondCalls.push({ method, args });
            return true;
          },
        }, { diagramKey: "two", armedTool: null, selectedKeys: [] });
    });
    await page.locator("#editing-canvas").focus();
    await page.keyboard.press("Control+z");
    await page.waitForFunction(() => window.editingCalls.some(call => call.method === "EditAsync" && call.args[0].kind === "undo"));
    assert.equal(await page.evaluate(() => window.secondCalls.filter(call => call.method !== "ViewportChangedAsync").length), 0);
    await page.evaluate(() => window.dmnModule.disposeDmnJointDiagram(document.getElementById("editing-canvas")));
    assert.equal(await page.locator("#second-canvas[data-dmn-mounted='true']").count(), 1);
    await page.locator("#second-canvas").focus();
    await page.keyboard.press("Control+y");
    await page.waitForFunction(() => window.secondCalls.some(call => call.method === "EditAsync" && call.args[0].kind === "redo"));
  } finally { await page.close(); }
});

test("canvas confirmation uses native modal focus containment and Escape cancellation", async () => {
  const page = await createEditingPage();
  try {
    await page.evaluate(() => {
      const dialog = document.createElement("dialog");
      dialog.innerHTML = '<button>Delete</button><button data-dmn-cancel>Cancel</button>';
      dialog.querySelector("[data-dmn-cancel]").onclick = () => { window.deleteCancelled = true; dialog.remove(); };
      document.body.append(dialog);
      window.dmnModule.showDmnCanvasConfirmation(dialog);
    });
    assert.equal(await page.locator("dialog").evaluate(dialog => dialog.matches(":modal")), true);
    assert.equal(await page.evaluate(() => document.activeElement.textContent), "Cancel");
    await page.keyboard.press("Tab");
    await page.keyboard.press("Tab");
    assert.equal(await page.evaluate(() => document.activeElement.closest("dialog") !== null), true);
    await page.keyboard.press("Escape");
    await page.waitForFunction(() => window.deleteCancelled === true);
    assert.equal(await page.locator("dialog").count(), 0);
  } finally { await page.close(); }
});

async function positionPage(page, item) {
  await page.locator(item).focus();
  await page.evaluate(() => window.scrollTo(300, 600));
  await page.waitForTimeout(30);
}

async function readColors(page) {
  return page.evaluate(() => {
    const style = (selector) => getComputedStyle(document.querySelector(selector));
    const systemColor = (name) => {
      const sample = document.createElement("span");
      sample.style.color = name;
      document.body.append(sample);
      const value = getComputedStyle(sample).color;
      sample.remove();
      return value;
    };
    return {
      foreground: style("#diagram").color,
      fill: style("#outline").fill,
      stroke: style("#outline").stroke,
      text: style("#shape-text").fill,
      edge: style("#edge-line").stroke,
      hit: style("#edge-hit").stroke,
      hitAdjustment: style("#edge-hit").forcedColorAdjust,
      listForeground: style("#list-item").color,
      listBackground: style("#list-item").backgroundColor,
      listOutline: style("#list-item").outlineColor,
      canvas: systemColor("Canvas"),
      canvasText: systemColor("CanvasText"),
      highlight: systemColor("Highlight"),
      highlightText: systemColor("HighlightText"),
    };
  });
}

function contrast(first, second) {
  const luminance = (color) => {
    const channels = color.match(/\d+(?:\.\d+)?/g).slice(0, 3).map((value) => {
      const channel = Number(value) / 255;
      return channel <= 0.04045 ? channel / 12.92 : ((channel + 0.055) / 1.055) ** 2.4;
    });
    return (0.2126 * channels[0]) + (0.7152 * channels[1]) + (0.0722 * channels[2]);
  };
  const values = [luminance(first), luminance(second)].sort((a, b) => b - a);
  return (values[0] + 0.05) / (values[1] + 0.05);
}

test("handled navigation and Shift navigation do not scroll focused diagram items", async () => {
  const page = await createPage();
  try {
    for (const item of ["#svg-item", "#list-item"]) {
      for (const key of ["ArrowLeft", "ArrowRight", "ArrowUp", "ArrowDown", "Home", "End", "Space"]) {
        for (const shift of [false, true]) {
          await positionPage(page, item);
          const beforeScroll = await page.evaluate(() => [window.scrollX, window.scrollY]);
          await page.keyboard.press(`${shift ? "Shift+" : ""}${key}`);
          await page.waitForTimeout(180);
          const afterScroll = await page.evaluate(() => [window.scrollX, window.scrollY]);
          const event = await page.evaluate(() => window.dmnKeyEvents.at(-1));
          assert.deepEqual(afterScroll, beforeScroll, `${item} ${shift ? "Shift+" : ""}${key}`);
          assert.equal(event.prevented, true, `${item} ${shift ? "Shift+" : ""}${key}`);
          assert.equal(event.shiftKey, shift);
        }
      }
    }

    await positionPage(page, "#outside");
    const beforeScroll = await page.evaluate(() => window.scrollY);
    await page.keyboard.press("ArrowDown");
    await page.waitForTimeout(300);
    assert.ok(await page.evaluate(() => window.scrollY) > beforeScroll, "outside control retains normal scrolling");
    assert.equal(await page.evaluate(() => window.dmnKeyEvents.at(-1).prevented), false);
  } finally {
    await page.close();
  }
});

test("Ctrl, Meta, and Alt navigation defaults remain available", async () => {
  const page = await createPage();
  try {
    for (const item of ["#svg-item", "#list-item"]) {
      for (const modifier of ["Control", "Meta", "Alt"]) {
        for (const shift of [false, true]) {
          await positionPage(page, item);
          await page.keyboard.press(`${modifier}+${shift ? "Shift+" : ""}ArrowDown`);
          const event = await page.evaluate(() => window.dmnKeyEvents.at(-1));
          assert.equal(event.prevented, false, `${item} ${modifier} ${shift ? "Shift" : ""}`);
        }
      }
    }
  } finally {
    await page.close();
  }
});

test("light, dark, and host theme overrides keep diagram text and edges readable", async () => {
  const page = await createPage({ colorScheme: "light" });
  try {
    let colors = await readColors(page);
    assert.ok(contrast(colors.text, colors.fill) >= 4.5, "light shape text contrast");
    assert.equal(colors.stroke, colors.foreground);
    assert.equal(colors.edge, colors.foreground);

    await page.emulateMedia({ colorScheme: "dark" });
    colors = await readColors(page);
    assert.ok(contrast(colors.text, colors.fill) >= 4.5, "default dark shape text contrast");
    assert.equal(colors.edge, colors.foreground);

    await page.evaluate(() => {
      const diagram = document.getElementById("diagram");
      diagram.style.setProperty("--dmn-diagram-stroke", "#e7f0ff");
      diagram.style.setProperty("--dmn-diagram-fill", "#112233");
      diagram.style.setProperty("--dmn-diagram-selection", "#ffba08");
      diagram.style.setProperty("--dmn-diagram-focus", "#5ad7ff");
      diagram.style.setProperty("--dmn-diagram-selected-background", "#354a60");
      document.getElementById("svg-item").classList.add("is-selected");
      document.getElementById("list-item").setAttribute("aria-pressed", "true");
    });
    colors = await readColors(page);
    assert.equal(colors.foreground, "rgb(231, 240, 255)");
    assert.equal(colors.fill, "rgb(17, 34, 51)");
    assert.equal(colors.stroke, "rgb(255, 186, 8)");
    assert.equal(colors.listBackground, "rgb(53, 74, 96)");
    assert.ok(contrast(colors.text, colors.fill) >= 4.5, "host override text contrast");
    await page.locator("#list-item").focus();
    assert.equal((await readColors(page)).listOutline, "rgb(90, 215, 255)");

    await page.emulateMedia({ colorScheme: "light" });
    await page.evaluate(() => {
      const diagram = document.getElementById("diagram");
      diagram.removeAttribute("style");
      const host = document.getElementById("host");
      host.style.colorScheme = "dark";
      host.style.color = "white";
    });
    colors = await readColors(page);
    assert.ok(contrast(colors.text, colors.fill) >= 4.5, "manually dark host text contrast");
  } finally {
    await page.close();
  }
});

test("forced colors use the system palette and preserve transparent edge hit targets", async () => {
  const page = await createPage({ forcedColors: "active" });
  try {
    await page.evaluate(() => {
      document.getElementById("svg-item").classList.add("is-selected");
      document.getElementById("edge").classList.add("is-selected");
      document.getElementById("list-item").setAttribute("aria-pressed", "true");
    });
    await page.locator("#list-item").focus();
    const colors = await readColors(page);
    assert.equal(colors.fill, colors.canvas);
    assert.equal(colors.text, colors.canvasText);
    assert.equal(colors.stroke, colors.highlight);
    assert.equal(colors.edge, colors.highlight);
    assert.equal(colors.listBackground, colors.highlight);
    assert.equal(colors.listForeground, colors.highlightText);
    assert.equal(colors.listOutline, colors.highlight);
    assert.equal(colors.hit, "rgba(0, 0, 0, 0)");
    assert.equal(colors.hitAdjustment, "none");
  } finally {
    await page.close();
  }
});

test("Node-free NuGet consumer loads the initializer and sends real Blazor keyboard requests", async () => {
  const hostDirectory = join(root, "artifacts", `dmn-browser-host-${process.pid}`);
  const fixtures = join(root, "tests", "Dmn.Tests", "Diagram", "BrowserHost");
  const packageVersion = `2.0.0-browser-test.${process.pid}`;
  let host;
  let page;
  const errors = [];
  try {
    await mkdir(hostDirectory, { recursive: true });
    for (const name of ["Program.cs", "App.razor", "Harness.razor", "Harness.razor.cs", "CanvasHarness.razor", "CanvasHarness.razor.cs"]) {
      await copyFile(join(fixtures, `${name}.fixture`), join(hostDirectory, name));
    }
    const project = join(hostDirectory, "DmnBrowserHost.csproj");
    const projectTemplate = await readFile(join(fixtures, "DmnBrowserHost.csproj.fixture"), "utf8");
    await writeFile(project, projectTemplate.replace("__DMN_TEST_VERSION__", packageVersion));

    const feed = join(hostDirectory, "feed");
    const pack = spawnSync("dotnet", [
      "pack", join(root, "src", "Dmn", "Hasseware.AspNetCore.Components.Dmn.csproj"),
      "-c", "Release", "-o", feed, `-p:PackageVersion=${packageVersion}`, "-v:q", "--nologo",
    ], { cwd: root, encoding: "utf8", windowsHide: true });
    assert.equal(pack.status, 0, `DMN package failed:\n${pack.stdout}\n${pack.stderr}`);
    const packagedInitializer = await readFile(join(scriptsDirectory, "dist", "Hasseware.AspNetCore.Components.Dmn.lib.module.js"));
    const manifest = JSON.parse(await readFile(
      join(root, "src", "Dmn", "obj", "Release", "net11.0", "staticwebassets.build.json"),
      "utf8",
    ));
    const gzipAsset = manifest.Assets.find((asset) =>
      asset.RelativePath === "Hasseware.AspNetCore.Components.Dmn.lib.module.js.gz"
      && asset.AssetTraitValue === "gzip");
    assert.ok(gzipAsset, "DMN project must produce a gzip alternative");
    assert.ok(gunzipSync(await readFile(gzipAsset.Identity)).equals(packagedInitializer), "source-project gzip matches Release TypeScript output");

    const unavailableNode = join(hostDirectory, "node-unavailable");
    await mkdir(unavailableNode);
    for (const executable of ["node", "npm"]) {
      const windows = process.platform === "win32";
      await writeFile(
        join(unavailableNode, `${executable}${windows ? ".cmd" : ""}`),
        windows ? "@echo off\r\nexit /b 127\r\n" : "#!/bin/sh\nexit 127\n",
        { mode: 0o755 },
      );
    }
    const environment = { ...process.env, PATH: `${unavailableNode}${delimiter}${process.env.PATH ?? ""}` };
    const fallback = process.env.NUGET_PACKAGES || join(homedir(), ".nuget", "packages");
    const config = join(hostDirectory, "NuGet.Config");
    const escapedFeed = feed.replaceAll("&", "&amp;").replaceAll('"', "&quot;").replaceAll("<", "&lt;");
    await writeFile(config, `<configuration>
      <packageSources>
        <clear />
        <add key="dmn-test" value="${escapedFeed}" />
        <add key="nuget" value="https://api.nuget.org/v3/index.json" />
      </packageSources>
      <packageSourceMapping>
        <clear />
        <packageSource key="dmn-test"><package pattern="Hasseware.AspNetCore.Components.Dmn" /></packageSource>
        <packageSource key="nuget"><package pattern="*" /></packageSource>
      </packageSourceMapping>
    </configuration>`);
    const restore = spawnSync("dotnet", [
      "restore", project, "--packages", join(hostDirectory, "packages"),
      "--configfile", config,
      `-p:RestoreFallbackFolders=${fallback}`, "-v:q", "--nologo",
    ], { cwd: root, env: environment, encoding: "utf8", windowsHide: true });
    assert.equal(restore.status, 0, `Node-free consumer restore failed:\n${restore.stdout}\n${restore.stderr}`);

    const installedPackage = join(hostDirectory, "packages", "hasseware.aspnetcore.components.dmn", packageVersion);
    const [fontLicense, pinnedLicense, packagedFiles] = await Promise.all([
      readFile(join(installedPackage, "licenses", "dmn-font-OFL.txt")),
      readFile(join(root, "icons", ".source", "dmn", "dmn-font-OFL.txt")),
      readdir(installedPackage, { recursive: true }),
    ]);
    assert.deepEqual(fontLicense, pinnedLicense);
    assert.ok(packagedFiles.every(file => !/(?:dmn\.svg|\.(?:woff2?|ttf|otf|eot))$/i.test(file)), "no DMN font ships in the NuGet package");

    const build = spawnSync("dotnet", ["build", project, "-c", "Release", "--no-restore", "-v:q", "--nologo"], {
      cwd: root,
      env: environment,
      encoding: "utf8",
      windowsHide: true,
    });
    assert.equal(build.status, 0, `Node-free consumer build failed:\n${build.stdout}\n${build.stderr}`);

    host = spawn("dotnet", [
      join(hostDirectory, "bin", "Release", "net11.0", "DmnBrowserHost.dll"),
      "--urls", "http://127.0.0.1:0",
    ], { cwd: hostDirectory, env: environment, windowsHide: true, stdio: ["ignore", "pipe", "pipe"] });

    const url = await new Promise((resolveUrl, reject) => {
      let output = "";
      const timer = setTimeout(() => reject(new Error(`Browser host did not start:\n${output}`)), 60000);
      const collect = (chunk) => {
        output += chunk.toString();
        const match = output.match(/Now listening on:\s*(http:\/\/\S+)/);
        if (match) {
          clearTimeout(timer);
          resolveUrl(match[1]);
        }
      };
      host.stdout.on("data", collect);
      host.stderr.on("data", collect);
      host.once("error", (error) => {
        clearTimeout(timer);
        reject(error);
      });
      host.once("exit", (code) => {
        clearTimeout(timer);
        reject(new Error(`Browser host exited with ${code}:\n${output}`));
      });
    });

    page = await browser.newPage({ viewport: { width: 1100, height: 800 } });
    page.on("pageerror", (error) => errors.push(error.message));
    page.on("console", (message) => {
      if (message.type() === "error") {
        errors.push(message.text());
      }
    });
    page.on("response", (response) => {
      if (response.status() >= 400) {
        errors.push(`${response.status()} ${response.url()}`);
      }
    });
    await page.goto(url);
    const moduleUrl = `${url}/_content/Hasseware.AspNetCore.Components.Dmn/Hasseware.AspNetCore.Components.Dmn.lib.module.js`;
    for (const encoding of ["gzip", "br", "identity"]) {
      const shippedModule = await page.request.get(moduleUrl, { headers: { "Accept-Encoding": encoding } });
      assert.equal(shippedModule.status(), 200, encoding);
      assert.match(shippedModule.headers()["content-type"] ?? "", /javascript/, encoding);
      assert.ok((await shippedModule.body()).equals(packagedInitializer), `${encoding} response matches packaged Release output`);
    }
    try {
      await page.locator("#ready[data-ready]").waitFor({ state: "attached", timeout: 30000 });
      await page.waitForFunction(
        () => document.querySelectorAll("[data-dmn-history-scope][data-dmn-history-active]").length === 2,
        null,
        { timeout: 30000 },
      );
    } catch (error) {
      throw new Error(`Blazor did not become interactive: ${errors.join("; ")}\n${await page.locator("body").innerHTML()}`, { cause: error });
    }
    const first = page.locator('[data-dmn-key="first"]');
    await first.focus();
    await page.evaluate(() => window.scrollTo(0, 700));
    const beforeScroll = await page.evaluate(() => window.scrollY);

    await page.keyboard.press("Shift+ArrowRight");
    await page.locator('#selection[data-count="1"]').waitFor();
    assert.equal(await page.locator("#selection").textContent(), "second:Extend");
    assert.equal(await page.evaluate(() => document.activeElement.getAttribute("data-dmn-key")), "second");
    await page.waitForTimeout(250);
    assert.equal(await page.evaluate(() => window.scrollY), beforeScroll);

    await page.keyboard.press("Shift+Space");
    await page.locator('#selection[data-count="2"]').waitFor();
    assert.equal(await page.locator("#selection").textContent(), "second:Extend");
    await page.waitForTimeout(250);
    assert.equal(await page.evaluate(() => window.scrollY), beforeScroll);

    await page.keyboard.press("ArrowLeft");
    await page.locator('#selection[data-count="3"]').waitFor();
    assert.equal(await page.locator("#selection").textContent(), "first:Replace");

    await page.evaluate(() => {
      window.bpmnHistoryCount = 0;
      window.parentKeys = [];
      window.scopeKeys = [];
      document.getElementById("bpmn-parent").addEventListener("keydown", (event) => {
        window.parentKeys.push({ key: event.key, prevented: event.defaultPrevented });
        const key = event.key.toLowerCase();
        if (!event.altKey && event.ctrlKey !== event.metaKey
          && (key === "z" || (key === "y" && event.ctrlKey && !event.shiftKey))) {
          window.bpmnHistoryCount++;
        }
      });
      Array.from(document.querySelectorAll("[data-dmn-history-scope]")).at(-1).addEventListener("keydown", (event) => {
        window.scopeKeys.push({ key: event.key, prevented: event.defaultPrevented });
      });
    });

    let historyCount = 0;
    for (const [shortcut, expected] of [
      ["Control+z", "Undo"],
      ["Control+Shift+z", "Redo"],
      ["Meta+z", "Undo"],
      ["Meta+Shift+z", "Redo"],
      ["Control+y", "Redo"],
    ]) {
      await page.locator("#surface").focus();
      await page.evaluate(() => window.scrollTo(0, 700));
      const scroll = await page.evaluate(() => window.scrollY);
      await page.keyboard.press(shortcut);
      historyCount++;
      await page.locator(`#history[data-count="${historyCount}"]`).waitFor();
      assert.equal(await page.locator("#history").textContent(), expected, shortcut);
      assert.equal(await page.evaluate(() => window.scopeKeys.at(-1).prevented), true, shortcut);
      assert.equal(await page.evaluate(() => window.bpmnHistoryCount), 0, shortcut);
      assert.equal(await page.locator("#outer-history").getAttribute("data-count"), "0", shortcut);
      assert.equal(await page.evaluate(() => window.scrollY), scroll, shortcut);
    }

    const nativeInput = page.locator("#native-input");
    await nativeInput.focus();
    await page.keyboard.type("native");
    await page.keyboard.press("Control+z");
    await page.waitForFunction(() => document.getElementById("native-input").value === "");
    assert.equal(await page.evaluate(() => window.scopeKeys.at(-1).prevented), false, "native input undo");
    assert.equal(await page.locator("#history").getAttribute("data-count"), `${historyCount}`);
    assert.equal(await page.evaluate(() => window.bpmnHistoryCount), 0);

    const editable = page.locator("#editable");
    await editable.focus();
    await page.keyboard.type("native");
    await page.keyboard.press("Control+z");
    await page.waitForFunction(() => document.getElementById("editable").textContent === "");
    assert.equal(await page.evaluate(() => window.scopeKeys.at(-1).prevented), false, "contenteditable undo");
    assert.equal(await page.locator("#history").getAttribute("data-count"), `${historyCount}`);
    assert.equal(await page.evaluate(() => window.bpmnHistoryCount), 0);

    await page.locator("#surface").focus();
    const parentEvents = await page.evaluate(() => window.parentKeys.length);
    await page.keyboard.press("Control+Alt+z");
    assert.ok(await page.evaluate(() => window.parentKeys.length) > parentEvents);
    assert.equal(await page.evaluate(() => window.scopeKeys.at(-1).prevented), false);
    assert.equal(await page.evaluate(() => window.bpmnHistoryCount), 0);

    const live = page.locator("#live-canvas");
    await live.locator('[data-dmn-mounted="true"]').waitFor();
    const summary = page.locator("#live-summary");
    assert.equal(await summary.getAttribute("data-nodes"), "2");
    await live.evaluate(root => {
      window.liveDragEvents = [];
      for (const name of ["pointerdown", "dragstart", "dragover", "drop"]) root.addEventListener(name, event =>
        window.liveDragEvents.push({ name, target: event.target.id, types: [...(event.dataTransfer?.types ?? [])] }));
    });
    await live.scrollIntoViewIfNeeded();
    const stencilBox = await page.locator("#live-stencil").boundingBox();
    const dropBox = await live.locator(".dmn-joint-diagram").boundingBox();
    await page.mouse.move(stencilBox.x + 20, stencilBox.y + 10);
    await page.mouse.down();
    await page.mouse.move(stencilBox.x + 40, stencilBox.y + 10, { steps: 3 });
    await page.mouse.move(dropBox.x + 550, dropBox.y + 200, { steps: 5 });
    await page.mouse.up();
    try {
      await page.locator('#live-summary[data-nodes="3"]').waitFor({ state: "attached", timeout: 5000 });
    } catch (error) {
      throw new Error(`Live stencil failed: ${JSON.stringify(await page.evaluate(() => ({
        events: window.liveDragEvents, summary: document.getElementById("live-summary").outerHTML,
        stencil: document.getElementById("live-stencil").outerHTML,
        status: document.querySelector("#live-canvas .dmn-canvas-status")?.textContent,
      })))} errors=${errors.join("; ")}`, { cause: error });
    }
    const liveKey = async shortcut => { await live.locator("[data-dmn-key]").first().focus(); await page.keyboard.press(shortcut); };
    const createdDecision = live.locator('[data-dmn-type="shape"][aria-label="Decision: Decision"][aria-pressed="true"]');
    await createdDecision.waitFor();
    await liveKey("Control+z");
    await page.locator('#live-summary[data-nodes="2"]').waitFor({ state: "attached" });
    await createdDecision.waitFor({ state: "detached" });
    await liveKey("Control+y");
    await page.locator('#live-summary[data-nodes="3"]').waitFor({ state: "attached" });
    await createdDecision.waitFor();

    const applicant = live.locator('[data-dmn-type="shape"][aria-label="Input data: Applicant"]');
    await applicant.click();
    const originalTransform = await applicant.getAttribute("transform");
    await page.keyboard.press("Shift+ArrowRight");
    await page.waitForFunction(original => document.querySelector('#live-canvas [aria-label="Input data: Applicant"]').getAttribute("transform") !== original, originalTransform);
    await applicant.focus();
    await page.keyboard.press("c");
    await live.locator('[data-dmn-type="shape"][aria-label="Decision: Eligibility"]').click();
    await page.locator('#live-summary[data-edges="1"]').waitFor({ state: "attached" });
    await live.locator('[data-dmn-type="shape"][aria-label="Decision: Eligibility"]').click();
    await page.keyboard.press("F2");
    await page.getByRole("textbox", { name: "Rename", exact: true }).fill("Changed decision");
    await page.keyboard.press("Enter");
    await live.locator('[data-dmn-type="shape"][aria-label="Decision: Changed decision"]').waitFor();

    await applicant.focus();
    await page.keyboard.press("Control+a");
    await page.locator('#live-summary[data-selected="4"]').waitFor({ state: "attached" });
    await page.keyboard.press("Control+d");
    await page.locator('#live-summary[data-nodes="6"][data-edges="2"]').waitFor({ state: "attached" });
    await liveKey("Control+z");
    await page.locator('#live-summary[data-nodes="3"][data-edges="1"]').waitFor({ state: "attached" });

    const pasteDisabled = async () => {
      await live.locator("[data-dmn-key]").first().focus();
      await page.keyboard.press("Shift+F10");
      await live.locator(".dmn-canvas-context-menu").waitFor();
      const paste = live.locator('.dmn-canvas-context-menu [data-dmn-command="paste"]');
      const disabled = (await paste.count()) === 0 || await paste.isDisabled();
      await page.keyboard.press("Escape");
      return disabled;
    };
    await page.locator("#live-access").click();
    await live.locator('.dmn-joint-diagram[data-dmn-readonly="true"]').waitFor({ state: "attached" });
    assert.equal(await pasteDisabled(), true, "read-only disables paste");
    await page.locator("#live-access").click();
    await live.locator('.dmn-joint-diagram[data-dmn-readonly="false"]').waitFor({ state: "attached" });
    assert.equal(await pasteDisabled(), false, "editable canvas pastes the copied selection");
    await live.locator('[data-dmn-type="shape"][aria-label="Decision: Changed decision"]').click();
    await page.keyboard.press("Delete");
    await live.locator('dialog[open]').waitFor();
    await page.keyboard.press("Escape");
    await live.locator("dialog").waitFor({ state: "detached" });
    assert.equal(await summary.getAttribute("data-nodes"), "3");
    await live.locator('[data-dmn-type="shape"][aria-label="Decision: Changed decision"]').focus();
    await page.keyboard.press("Delete");
    await live.locator('dialog[open] button:not([data-dmn-cancel])').click();
    await page.locator('#live-summary[data-nodes="2"][data-edges="0"]').waitFor({ state: "attached" });
    assert.equal(await summary.textContent(), "");
    assert.deepEqual(errors, []);
  } catch (error) {
    const state = page === undefined ? null : await page.evaluate(() => ({
      summary: document.getElementById("live-summary")?.outerHTML,
      status: document.querySelector("#live-canvas .dmn-canvas-status")?.textContent,
      focus: document.activeElement?.outerHTML?.slice(0, 500),
      shapes: [...document.querySelectorAll("#live-canvas [data-dmn-key]")].map(element => ({
        key: element.getAttribute("data-dmn-key"), name: element.getAttribute("aria-label"),
        selected: element.getAttribute("aria-pressed"), transform: element.getAttribute("transform"),
      })),
    }));
    throw new Error(`Live canvas failed: ${JSON.stringify(state)} errors=${errors.join("; ")}`, { cause: error });
  } finally {
    await page?.close();
    if (host && host.exitCode === null && host.signalCode === null) {
      const exited = new Promise((resolveExit) => host.once("exit", resolveExit));
      host.kill();
      await exited;
    }
    await rm(hostDirectory, { recursive: true, force: true, maxRetries: 5, retryDelay: 200 });
  }
});
