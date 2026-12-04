const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const test = require('node:test');
const vm = require('node:vm');

const authScript = fs.readFileSync(
    path.join(__dirname, '..', 'js', 'auth.js'),
    'utf8'
);

function createElement() {
    const listeners = new Map();
    return {
        value: '',
        disabled: false,
        hidden: false,
        textContent: '',
        className: '',
        style: {},
        classList: {
            add() {},
            remove() {}
        },
        addEventListener(eventName, callback) {
            listeners.set(eventName, callback);
        },
        async dispatch(eventName, event = {}) {
            await listeners.get(eventName)?.(event);
        },
        setAttribute() {},
        focus() {}
    };
}

function createAuthPage() {
    const elementIds = [
        'emailInput',
        'passkeyInput',
        'passkeyActions',
        'btnRequestPasskey',
        'btnLoginWithPasskey',
        'passkeyStatus',
        'newAccountPrompt',
        'btnGoogle',
        'btnFacebook',
        'firstName',
        'lastName',
        'accountEmail',
        'btnCreateAccount',
        'createAccountStatus',
        'createAccountLoginLink',
        'linkToCreateAccount',
        'linkToCreateAccountFromPasskey',
        'linkToSignInFromCreate',
        'linkToPasskeyLoginFromCreate',
        'signInPanel',
        'createAccountPanel'
    ];
    const elements = new Map(elementIds.map(id => [id, createElement()]));
    const documentListeners = new Map();
    const window = {
        location: { search: '', pathname: '/', assign() {} },
        history: { replaceState() {} },
        matchMedia: () => ({ matches: false }),
        scrollTo() {}
    };
    const document = {
        title: 'LogAuth',
        getElementById: id => elements.get(id) ?? null,
        addEventListener(eventName, callback) {
            documentListeners.set(eventName, callback);
        }
    };

    vm.runInNewContext(authScript, {
        document,
        window,
        URLSearchParams,
        console,
        setTimeout() {},
        fetch: async () => ({ ok: true, json: async () => ({ success: true }) })
    });
    documentListeners.get('DOMContentLoaded')();

    return {
        element: id => elements.get(id),
        input: async (id, value) => {
            const element = elements.get(id);
            element.value = value;
            await element.dispatch('input');
        }
    };
}

test('passkey request stays disabled until the email is valid', async () => {
    const page = createAuthPage();
    const requestButton = page.element('btnRequestPasskey');

    assert.equal(requestButton.disabled, true);
    await page.input('emailInput', 'invalid');
    assert.equal(requestButton.disabled, true);
    await page.input('emailInput', 'person@example.com');
    assert.equal(requestButton.disabled, false);
});

test('passkey sign-in stays disabled until email and six-digit passkey are valid', async () => {
    const page = createAuthPage();
    const loginButton = page.element('btnLoginWithPasskey');

    assert.equal(loginButton.disabled, true);
    await page.input('emailInput', 'person@example.com');
    assert.equal(loginButton.disabled, true);
    await page.input('passkeyInput', '12345');
    assert.equal(loginButton.disabled, true);
    await page.input('passkeyInput', '123456');
    assert.equal(loginButton.disabled, false);
    await page.input('emailInput', 'invalid');
    assert.equal(loginButton.disabled, true);
});

test('account creation stays disabled until all required fields are valid', async () => {
    const page = createAuthPage();
    const createButton = page.element('btnCreateAccount');

    assert.equal(createButton.disabled, true);
    await page.input('firstName', 'Ada');
    await page.input('lastName', 'Lovelace');
    await page.input('accountEmail', 'invalid');
    assert.equal(createButton.disabled, true);
    await page.input('accountEmail', 'ada@example.com');
    assert.equal(createButton.disabled, false);
});
