/**
 * LogAuth SSO Login - Authentication JavaScript
 * Handles email + 6-digit passkey authentication and Supabase OAuth redirects.
 */

(function () {
    'use strict';

    const CONFIG = {
        requestPasskeyEndpoint: '/api/v1/request-passkey',
        registerEndpoint: '/api/v1/register',
        loginWithPasskeyEndpoint: '/api/v1/login-with-passkey'
    };

    const emailInput = document.getElementById('emailInput');
    const passkeyInput = document.getElementById('passkeyInput');
    const passkeyActions = document.getElementById('passkeyActions');
    const btnRequestPasskey = document.getElementById('btnRequestPasskey');
    const btnLoginWithPasskey = document.getElementById('btnLoginWithPasskey');
    const passkeyStatus = document.getElementById('passkeyStatus');
    const newAccountPrompt = document.getElementById('newAccountPrompt');
    const btnGoogle = document.getElementById('btnGoogle');
    const btnFacebook = document.getElementById('btnFacebook');

    // Account creation elements
    const firstNameInput = document.getElementById('firstName');
    const lastNameInput = document.getElementById('lastName');
    const accountEmailInput = document.getElementById('accountEmail');
    const btnCreateAccount = document.getElementById('btnCreateAccount');
    const createAccountStatus = document.getElementById('createAccountStatus');
    const createAccountLoginLink = document.getElementById('createAccountLoginLink');
    const linkToCreateAccount = document.getElementById('linkToCreateAccount');
    const linkToCreateAccountFromPasskey = document.getElementById('linkToCreateAccountFromPasskey');
    const linkToSignInFromCreate = document.getElementById('linkToSignInFromCreate');
    const linkToPasskeyLoginFromCreate = document.getElementById('linkToPasskeyLoginFromCreate');
    let requestingPasskey = false;
    let loggingIn = false;
    let loginSucceeded = false;
    let creatingAccount = false;

    function showStatus(elementId, message, type = 'info') {
        const el = document.getElementById(elementId);
        if (!el) return;
        el.textContent = message;
        el.className = 'status-message ' + type;
        el.setAttribute('role', 'status');
        el.setAttribute('aria-live', 'polite');
    }

    function initiateOAuthRedirect(provider) {
        if (provider !== 'google' && provider !== 'facebook') {
            showStatus('passkeyStatus', 'This social sign-in provider is not supported.', 'error');
            return;
        }

        window.location.assign('/auth/' + provider);
    }

    function isValidEmail(email) {
        return /^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(email);
    }

    function isValidPasskey(code) {
        return /^\d{6}$/.test(code);
    }

    function updateRequestPasskeyButton() {
        btnRequestPasskey.disabled = requestingPasskey || !isValidEmail(emailInput.value.trim());
    }

    function updatePasskeyLoginButton() {
        const email = emailInput.value.trim();
        const passkey = passkeyInput.value.replace(/\s/g, '').trim();
        btnLoginWithPasskey.disabled =
            loggingIn || loginSucceeded || !isValidEmail(email) || !isValidPasskey(passkey);
    }

    function updateCreateAccountButton() {
        btnCreateAccount.disabled =
            creatingAccount ||
            !firstNameInput.value.trim() ||
            !lastNameInput.value.trim() ||
            !isValidEmail(accountEmailInput.value.trim());
    }

    async function requestPasskey() {
        const email = emailInput.value.trim();

        if (!isValidEmail(email)) {
            showStatus('passkeyStatus', 'Please enter a valid email address.', 'error');
            return;
        }

        requestingPasskey = true;
        updateRequestPasskeyButton();
        btnRequestPasskey.textContent = 'Requesting...';
        showStatus('passkeyStatus', '', 'info');
        newAccountPrompt.hidden = true;

        try {
            const response = await fetch(CONFIG.requestPasskeyEndpoint, {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({ Email: email })
            });

            const data = await response.json();

            if (response.ok && data.success) {
                if (data.requiresEmailVerification) {
                    passkeyActions.style.display = 'none';
                    passkeyInput.value = '';
                    updatePasskeyLoginButton();
                    showStatus('passkeyStatus', data.message || 'Please verify your email address before requesting a passkey.', 'success');
                    newAccountPrompt.hidden = true;
                    return;
                }

                passkeyActions.style.display = 'block';
                updatePasskeyLoginButton();
                showStatus('passkeyStatus', data.message || 'If an account exists for this address, a passkey has been emailed.', 'success');
                newAccountPrompt.hidden = false;
            } else {
                showStatus('passkeyStatus', data.error || 'Unable to send a passkey email. Please try again later.', 'error');
            }
        } catch (error) {
            console.error('Error requesting passkey:', error);
            showStatus('passkeyStatus', 'Network error. Please try again.', 'error');
        } finally {
            requestingPasskey = false;
            updateRequestPasskeyButton();
            btnRequestPasskey.textContent = 'Request Passkey';
        }
    }

    async function loginWithPasskey() {
        const email = emailInput.value.trim();
        const passkey = passkeyInput.value.replace(/\s/g, '').trim();

        if (!isValidEmail(email)) {
            showStatus('passkeyStatus', 'Please enter a valid email address.', 'error');
            return;
        }

        if (!isValidPasskey(passkey)) {
            showStatus('passkeyStatus', 'Please enter a valid 6-digit passkey.', 'error');
            return;
        }

        loggingIn = true;
        updatePasskeyLoginButton();
        btnLoginWithPasskey.textContent = 'Signing in...';
        showStatus('passkeyStatus', '', 'info');

        try {
            const response = await fetch(CONFIG.loginWithPasskeyEndpoint, {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({ Email: email, Passkey: passkey }),
                credentials: 'include'
            });

            const data = await response.json();

            if (data.success) {
                loginSucceeded = true;
                updatePasskeyLoginButton();
                showStatus('passkeyStatus', 'Sign-in successful! Redirecting...', 'success');
                console.log('User profile:', data.user);
                setTimeout(() => {
                    window.location.assign('/welcome.html');
                }, 1500);
            } else {
                showStatus('passkeyStatus', data.error || 'Invalid email or passkey.', 'error');
            }
        } catch (error) {
            console.error('Error during passkey login:', error);
            showStatus('passkeyStatus', 'Network error. Please try again.', 'error');
        } finally {
            loggingIn = false;
            updatePasskeyLoginButton();
            btnLoginWithPasskey.textContent = 'Sign in with Passkey';
        }
    }

    async function createAccount() {
        const email = accountEmailInput.value.trim();
        const firstName = firstNameInput.value.trim();
        const lastName = lastNameInput.value.trim();

        if (!isValidEmail(email)) {
            showCreateAccountStatus('Please enter a valid email address.', 'error');
            return;
        }

        if (!firstName || !lastName) {
            showCreateAccountStatus('Please enter both first and last name.', 'error');
            return;
        }

        creatingAccount = true;
        updateCreateAccountButton();
        btnCreateAccount.textContent = 'Creating...';
        createAccountStatus.style.display = 'none';
        createAccountLoginLink.style.display = 'none';

        try {
            const response = await fetch(CONFIG.registerEndpoint, {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({ Email: email, FullName: `${firstName} ${lastName}` })
            });

            const data = await response.json();

            if (response.ok && data.success) {
                if (data.emailVerificationSent === false) {
                    showCreateAccountStatus(
                        data.error || 'Your account was created, but the verification email could not be sent. Please try again to request another email.',
                        'error');
                } else if (data.error && data.error.includes('already exists')) {
                    // User already exists — show error with link to passkey login
                    showCreateAccountStatus('An account with this email already exists.', 'error');
                    createAccountLoginLink.style.display = 'block';
                } else {
                    // New account created — prompt to verify email
                    showCreateAccountStatus('Account created! Please check your email to verify your address before logging in.', 'success');
                }
            } else {
                showCreateAccountStatus(data.error || 'Unable to create account. Please try again later.', 'error');
            }
        } catch (error) {
            console.error('Error creating account:', error);
            showCreateAccountStatus('Network error. Please try again.', 'error');
        } finally {
            creatingAccount = false;
            updateCreateAccountButton();
            btnCreateAccount.textContent = 'Create Account';
        }
    }

    function showCreateAccountStatus(message, type = 'info') {
        createAccountStatus.textContent = message;
        createAccountStatus.className = 'status-message ' + type;
        createAccountStatus.style.display = 'block';
    }

    function showSignInPanel() {
        const signInPanel = document.getElementById('signInPanel');
        const createAccountPanel = document.getElementById('createAccountPanel');
        if (signInPanel) signInPanel.classList.add('active');
        if (createAccountPanel) createAccountPanel.classList.remove('active');
        if (createAccountPanel) createAccountPanel.style.display = 'none';
        if (signInPanel) signInPanel.style.display = 'flex';
        // Reset create account form status
        if (createAccountStatus) createAccountStatus.style.display = 'none';
        if (createAccountLoginLink) createAccountLoginLink.style.display = 'none';
    }

    function showCreateAccountPanel() {
        const signInPanel = document.getElementById('signInPanel');
        const createAccountPanel = document.getElementById('createAccountPanel');
        if (signInPanel) signInPanel.classList.remove('active');
        if (createAccountPanel) createAccountPanel.classList.add('active');
        if (signInPanel) signInPanel.style.display = 'none';
        if (createAccountPanel) createAccountPanel.style.display = 'flex';
        // Reset passkey status
        if (passkeyStatus) passkeyStatus.textContent = '';
        if (passkeyStatus) passkeyStatus.style.display = 'none';
        if (window.matchMedia('(max-height: 600px)').matches) {
            window.scrollTo(0, 0);
        }
    }

    document.addEventListener('DOMContentLoaded', function () {
        const oauthError = new URLSearchParams(window.location.search).get('oauthError');
        if (oauthError === 'supabase_oauth_failed') {
            showStatus('passkeyStatus', 'Social sign-in could not be completed. Please try again.', 'error');
            window.history.replaceState({}, document.title, window.location.pathname);
        }

        if (emailInput) {
            emailInput.addEventListener('input', function () {
                const email = emailInput.value.trim();
                updateRequestPasskeyButton();
                if (isValidEmail(email)) {
                    passkeyActions.style.display = 'block';
                    passkeyInput.disabled = false;
                } else {
                    passkeyActions.style.display = 'none';
                    passkeyInput.disabled = true;
                    passkeyInput.value = '';
                    showStatus('passkeyStatus', '', 'info');
                }
                updatePasskeyLoginButton();
            });
        }

        if (passkeyInput) {
            passkeyInput.addEventListener('input', function () {
                passkeyInput.value = passkeyInput.value.replace(/\s/g, '').slice(0, 6);
                updatePasskeyLoginButton();
                showStatus('passkeyStatus', '', 'info');
            });
        }

        [firstNameInput, lastNameInput, accountEmailInput].forEach(input => {
            if (input) {
                input.addEventListener('input', updateCreateAccountButton);
            }
        });

        updateRequestPasskeyButton();
        updatePasskeyLoginButton();
        updateCreateAccountButton();

        if (btnRequestPasskey) {
            btnRequestPasskey.addEventListener('click', requestPasskey);
        }

        if (btnLoginWithPasskey) {
            btnLoginWithPasskey.addEventListener('click', loginWithPasskey);
        }

        if (btnGoogle) {
            btnGoogle.addEventListener('click', function () {
                initiateOAuthRedirect('google');
            });
        }

        if (btnFacebook) {
            btnFacebook.addEventListener('click', function () {
                initiateOAuthRedirect('facebook');
            });
        }

        if (btnCreateAccount) {
            btnCreateAccount.addEventListener('click', createAccount);
        }

        if (linkToCreateAccount) {
            linkToCreateAccount.addEventListener('click', function (e) {
                e.preventDefault();
                showCreateAccountPanel();
            });
        }

        if (linkToCreateAccountFromPasskey) {
            linkToCreateAccountFromPasskey.addEventListener('click', function (e) {
                e.preventDefault();
                accountEmailInput.value = emailInput.value.trim();
                showCreateAccountPanel();
            });
        }

        if (linkToSignInFromCreate) {
            linkToSignInFromCreate.addEventListener('click', function (e) {
                e.preventDefault();
                showSignInPanel();
            });
        }

        if (linkToPasskeyLoginFromCreate) {
            linkToPasskeyLoginFromCreate.addEventListener('click', function (e) {
                e.preventDefault();
                showSignInPanel();
                if (emailInput) {
                    emailInput.focus();
                }
            });
        }

        window.SsoAuth = {
            initiateOAuthRedirect: initiateOAuthRedirect,
            requestPasskey: requestPasskey,
            loginWithPasskey: loginWithPasskey,
            createAccount: createAccount
        };
    });
})();
