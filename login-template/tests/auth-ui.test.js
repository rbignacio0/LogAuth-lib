const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const test = require("node:test");
const vm = require("node:vm");

const authScript = fs.readFileSync(
  path.join(__dirname, "..", "js", "auth.js"),
  "utf8",
);

function createElement() {
  const listeners = new Map();
  return {
    value: "",
    disabled: false,
    hidden: false,
    textContent: "",
    className: "",
    style: {},
    classList: {
      add() {},
      remove() {},
    },
    addEventListener(eventName, callback) {
      listeners.set(eventName, callback);
    },
    async dispatch(eventName, event = {}) {
      await listeners.get(eventName)?.(event);
    },
    setAttribute() {},
    focus() {},
  };
}

function createAuthPage(
  fetchImpl = async () => ({
    ok: true,
    status: 200,
    json: async () => ({ success: true }),
  }),
) {
  const elementIds = [
    "emailInput",
    "passkeyInput",
    "passkeyActions",
    "btnRequestPasskey",
    "btnLoginWithPasskey",
    "passkeyStatus",
    "newAccountPrompt",
    "btnGoogle",
    "btnFacebook",
    "firstName",
    "lastName",
    "accountEmail",
    "btnCreateAccount",
    "createAccountStatus",
    "createAccountLoginLink",
    "linkToCreateAccount",
    "linkToCreateAccountFromPasskey",
    "linkToSignInFromCreate",
    "linkToPasskeyLoginFromCreate",
    "signInPanel",
    "createAccountPanel",
    "loginStatus",
  ];
  const elements = new Map(elementIds.map((id) => [id, createElement()]));
  const documentListeners = new Map();
  const window = {
    location: { search: "", pathname: "/", assign() {} },
    history: { replaceState() {} },
    matchMedia: () => ({ matches: false }),
    scrollTo() {},
  };
  const document = {
    title: "LogAuth",
    getElementById: (id) => elements.get(id) ?? null,
    addEventListener(eventName, callback) {
      documentListeners.set(eventName, callback);
    },
  };

  vm.runInNewContext(authScript, {
    document,
    window,
    URLSearchParams,
    console,
    setTimeout() {},
    fetch: fetchImpl,
  });
  documentListeners.get("DOMContentLoaded")();

  return {
    element: (id) => elements.get(id),
    input: async (id, value) => {
      const element = elements.get(id);
      element.value = value;
      await element.dispatch("input");
    },
  };
}

test("passkey request stays disabled until the email is valid", async () => {
  const page = createAuthPage();
  const requestButton = page.element("btnRequestPasskey");

  assert.equal(requestButton.disabled, true);
  await page.input("emailInput", "invalid");
  assert.equal(requestButton.disabled, true);
  await page.input("emailInput", "person@example.com");
  assert.equal(requestButton.disabled, false);
});

test("passkey sign-in stays disabled until email and six-digit passkey are valid", async () => {
  const page = createAuthPage();
  const loginButton = page.element("btnLoginWithPasskey");

  assert.equal(loginButton.disabled, true);
  await page.input("emailInput", "person@example.com");
  assert.equal(loginButton.disabled, true);
  await page.input("passkeyInput", "12345");
  assert.equal(loginButton.disabled, true);
  await page.input("passkeyInput", "123456");
  assert.equal(loginButton.disabled, false);
  await page.input("emailInput", "invalid");
  assert.equal(loginButton.disabled, true);
});

test("login page references the generated logo and favicon assets", () => {
  const templateDir = path.join(__dirname, "..");
  const html = fs.readFileSync(path.join(templateDir, "index.html"), "utf8");

  assert.match(
    html,
    /<link rel="icon" href="assets\/favicon\.ico" sizes="any">/,
  );
  assert.match(
    html,
    /<link rel="icon" href="assets\/favicon\.png" sizes="32x32" type="image\/png">/,
  );
  assert.match(
    html,
    /<link rel="apple-touch-icon" href="assets\/apple-touch-icon\.png">/,
  );
  assert.match(
    html,
    /<img src="assets\/company-logo\.png"[^>]*class="company-logo"/,
  );

  for (const assetName of [
    "company-logo.png",
    "favicon.ico",
    "favicon.png",
    "apple-touch-icon.png",
  ]) {
    const assetPath = path.join(templateDir, "assets", assetName);
    assert.equal(fs.existsSync(assetPath), true, `${assetName} should exist`);
    assert.ok(
      fs.statSync(assetPath).size > 0,
      `${assetName} should not be empty`,
    );
  }

  const pngDimensions = new Map([
    ["company-logo.png", [200, 200]],
    ["favicon.png", [32, 32]],
    ["apple-touch-icon.png", [180, 180]],
  ]);

  for (const [assetName, expectedSize] of pngDimensions) {
    const bytes = fs.readFileSync(path.join(templateDir, "assets", assetName));
    assert.equal(bytes.subarray(1, 4).toString("ascii"), "PNG");
    assert.equal(bytes.readUInt32BE(16), expectedSize[0]);
    assert.equal(bytes.readUInt32BE(20), expectedSize[1]);
    assert.equal(bytes[25], 6, `${assetName} should use RGBA PNG color type`);
  }
});

test("social sign-in shows an actionable message for 503 configuration errors", async () => {
  const page = createAuthPage(async () => ({
    type: "basic",
    status: 503,
    json: async () => ({ detail: "Supabase:AnonKey is not configured." }),
  }));

  await page.element("btnGoogle").dispatch("click");

  assert.equal(
    page.element("loginStatus").textContent,
    "Supabase:AnonKey is not configured.",
  );
  assert.equal(page.element("loginStatus").className, "status-message error");
});

test("account creation stays disabled until all required fields are valid", async () => {
  const page = createAuthPage();
  const createButton = page.element("btnCreateAccount");

  assert.equal(createButton.disabled, true);
  await page.input("firstName", "Ada");
  await page.input("lastName", "Lovelace");
  await page.input("accountEmail", "invalid");
  assert.equal(createButton.disabled, true);
  await page.input("accountEmail", "ada@example.com");
  assert.equal(createButton.disabled, false);
});
