import { readdirSync, readFileSync } from 'node:fs';
import { join } from 'node:path';
import type { Page } from '@playwright/test';
import { AccountServers, CODE, SESSION } from '../fixtures/accounts';
import { expect, message, test as base } from '../fixtures/app';
import { Phone } from '../fixtures/phone';
import { canSignIn, filesHolding, keptSignIn, WHY_NOT } from '../fixtures/safe';
import { accessible, menu, phoneSettings, question } from '../fixtures/screens';

// The program beside servers of the test's own: they are up before it starts, as their address is in its settings.
const test = base.extend<{ servers: AccountServers }>({
  servers: async ({}, use) => {
    const servers = new AccountServers();
    await use(servers);
  },
  settings: async ({ servers }, use) => {
    const url = await servers.start();
    await use({ Accounts__AuthUrl: url, Accounts__ServerUrl: url });
    await servers.stop();
  },
});

/** Pro, bought in the App Store, with most of a year to go. */
const YEARLY = { tier: 'pro', kind: 'yearly', store: 'apple', started: '2026-12-01T00:00:00Z', until: '2099-12-01T12:00:00Z', renews: true };

const PHONE = { id: 'phone', kind: 'phone', name: "Jo's iPhone", seenAt: '2026-12-20T10:00:00Z' };

async function settings(page: Page) {
  await menu(page, 'Settings');
  return page.getByRole('dialog', { name: 'Settings' });
}

async function signIn(page: Page) {
  const window = await settings(page);
  await window.getByLabel('Email address').fill('jo@example.com');
  await window.getByRole('button', { name: 'Email me a code' }).click();
  await window.getByLabel('Code').fill(CODE);
  await window.getByRole('button', { name: 'Sign in' }).click();
  await expect(message(page, 'Signed in as jo@example.com.')).toBeVisible();
  return window;
}

test.describe('the account, in Settings on a computer', () => {
  test.skip(!canSignIn, WHY_NOT);

  test('signs in with an emailed code, stays signed in after a restart, removes a phone and signs out', async ({ page, program, servers }) => {
    await page.goto('/');
    const window = await settings(page);
    await accessible(page, 'Settings, signed out');
    await window.getByLabel('Email address').fill('jo@example.com');
    await window.getByLabel('Email address').press('Enter');
    await expect(window.getByRole('status')).toHaveText('Check jo@example.com for an email from Trovolve. The code in it works once, for 5 minutes. If none has come after a minute, look in your junk mail, or ask for another code. If your account has a password, the email says so: sign in with that instead.');
    await accessible(page, 'Settings, the code');
    await window.getByLabel('Code').fill('111111');
    await window.getByLabel('Code').press('Enter');
    await expect(message(page, /That code does not work/)).toBeVisible();
    await window.getByLabel('Code').fill(CODE);
    await window.getByLabel('Code').press('Enter');
    await expect(message(page, 'Signed in as jo@example.com.')).toBeVisible();
    expect(servers.codes).toEqual(['jo@example.com']);

    // Kept sealed, or in the Keychain: neither the address, the key nor the sign-in can be read from it without opening it,
    // in any file of the program's, its database and log among them, or in what it said.
    const secrets = ['jo@example.com', [...servers.devices.keys()][0], SESSION];
    const kept = keptSignIn(program.data);
    expect(kept).not.toBeNull();
    for (const secret of secrets) expect(kept).not.toContain(secret);
    servers.devices.set('phone', PHONE);
    await program.restart(() => {
      expect(filesHolding(program.data, secrets)).toEqual([]);
      // The search does find what is there: the words every database of LiteDB's begins with.
      expect(filesHolding(program.data, ['This is a LiteDB file'])).toContain('trovolve.db');
    });
    for (const secret of secrets) expect(program.said.join('')).not.toContain(secret);
    await page.reload();
    await settings(page);
    const devices = window.getByRole('list', { name: 'Signed in on' }).getByRole('listitem');
    await expect(devices).toHaveCount(2);
    await expect(devices.first()).toContainText('Computer · This computer');
    await accessible(page, 'Settings, signed in');
    await window.getByRole('button', { name: "Remove Jo's iPhone" }).click();
    await question(page).getByRole('button', { name: 'Sign out' }).click();
    await expect(message(page, "Signed out Jo's iPhone.")).toBeVisible();
    await expect(devices).toHaveCount(1);
    expect(servers.devices.has('phone')).toBe(false);

    await window.getByRole('button', { name: 'Sign out…' }).click();
    // Escape puts the question away, not Settings under it.
    await page.keyboard.press('Escape');
    await expect(question(page)).toBeHidden();
    await window.getByRole('button', { name: 'Sign out…' }).click();
    await question(page).getByRole('button', { name: 'Sign out' }).click();
    await expect(message(page, 'Signed out.')).toBeVisible();
    await expect(window.getByLabel('Email address')).toBeVisible();
    expect(servers.devices.size).toBe(0);
    expect(keptSignIn(program.data)).toBeNull();
  });

  test('has the plan of the account while signed in, and the free plan once signed out', async ({ page, servers }) => {
    servers.plan = YEARLY;
    await page.goto('/');
    await expect(page.getByText('Trovolve Free')).toBeVisible();
    const window = await signIn(page);
    await expect(window.getByText('Yearly plan · renews Dec 1, 2099 · bought in the App Store')).toBeVisible();
    await expect(page.getByTitle('Yearly plan · renews Dec 1, 2099')).toHaveText('Trovolve Pro');
    await accessible(page, 'Settings, with a plan');
    await window.getByRole('button', { name: 'Sign out…' }).click();
    await expect(question(page)).toContainText('Trovolve Pro stops on this computer until you sign in again.');
    await question(page).getByRole('button', { name: 'Sign out' }).click();
    await expect(page.getByText('Trovolve Free')).toBeVisible();
  });

  test('says once that the plan was cancelled and until when it lasts, as the person comes back to Trovolve', async ({ page, servers }) => {
    const said = 'Your subscription is cancelled. You will continue to have access until December 1, 2099.';
    servers.plan = YEARLY;
    await page.goto('/');
    await signIn(page);
    await expect(page.getByTitle('Yearly plan · renews Dec 1, 2099')).toHaveText('Trovolve Pro');
    // The service has just asked, so it asks again only after its ten seconds.
    await page.waitForTimeout(10_500);
    servers.plan = { ...YEARLY, renews: false };
    await page.evaluate(() => window.dispatchEvent(new Event('focus')));
    await expect(message(page, said)).toBeVisible();
    await expect(page.getByTitle('Yearly plan · ends Dec 1, 2099')).toHaveText('Trovolve Pro');
    // Kept by the program, so neither a reload nor another browser says it again.
    await page.reload();
    await expect(page.getByTitle('Yearly plan · ends Dec 1, 2099')).toHaveText('Trovolve Pro');
    await page.waitForTimeout(1_000);
    await expect(message(page, said)).toBeHidden();
  });

  test('makes an account with a password, signs in with it, and changes it, which signs every other device out', async ({ page, program, servers }) => {
    await page.goto('/');
    const window = await settings(page);
    await window.getByRole('button', { name: 'Use a password' }).click();
    await accessible(page, 'Settings, the password');
    await window.getByRole('button', { name: 'Create an account' }).click();
    await window.getByLabel('Email address').fill('jo@example.com');
    await window.getByLabel('Email address').press('Enter');
    await window.getByLabel('Code').fill(CODE);
    await window.getByLabel(/^New password/).fill('first password');
    await accessible(page, 'Settings, setting a password');
    await window.getByRole('button', { name: 'Set password' }).click();
    await expect(message(page, /Use a password of at least 10 characters, with a capital letter/)).toBeVisible();
    await window.getByLabel(/^New password/).fill('First password 1!');
    await window.getByLabel(/^New password/).press('Enter');
    await expect(message(page, 'Password set. Signed in as jo@example.com.')).toBeVisible();
    expect([servers.codes, servers.passwordCodes]).toEqual([[], ['jo@example.com']]);

    await window.getByRole('button', { name: 'Sign out…' }).click();
    await question(page).getByRole('button', { name: 'Sign out' }).click();
    // It starts with the password now, where a password manager can fill one in, after a reload too.
    await expect(window.getByLabel('Password', { exact: true })).toBeVisible();
    await page.reload();
    await settings(page);
    await window.getByLabel('Email address').fill('jo@example.com');
    await window.getByLabel('Password', { exact: true }).fill('not that one');
    await window.getByLabel('Password', { exact: true }).press('Enter');
    await expect(message(page, /That password does not go with that email address/)).toBeVisible();
    await window.getByLabel('Password', { exact: true }).fill('First password 1!');
    await window.getByRole('button', { name: 'Sign in' }).click();
    await expect(message(page, /^Signed in as jo@example\.com\./)).toBeVisible();
    const secrets = ['jo@example.com', 'First password', [...servers.devices.keys()][0], SESSION];
    await program.restart(() => expect(filesHolding(program.data, secrets)).toEqual([]));
    for (const secret of secrets) expect(program.said.join('')).not.toContain(secret);
    await page.reload();
    await settings(page);
    await expect(window.getByText('Signed in as jo@example.com')).toBeVisible();

    servers.devices.set('phone', PHONE);
    await window.getByRole('button', { name: 'Change password…' }).click();
    await window.getByRole('button', { name: 'Email me a code' }).click();
    await window.getByLabel('Code').fill(CODE);
    await window.getByLabel(/^New password/).fill('Second password 2?');
    await window.getByRole('button', { name: 'Set password' }).click();
    await expect(message(page, 'Password set. Every other device was signed out.')).toBeVisible();
    await expect(window.getByRole('list', { name: 'Signed in on' }).getByRole('listitem')).toHaveCount(1);
    expect(servers.password).toBe('Second password 2?');

    // Deleting later asks for the password, as this account is sent no codes.
    servers.fresh = false;
    await window.getByRole('button', { name: 'Delete account…' }).click();
    await question(page).getByRole('button', { name: 'Delete account' }).click();
    await window.getByLabel('Password', { exact: true }).fill('Second password 2?');
    await window.getByRole('button', { name: 'Delete account' }).click();
    await expect(message(page, 'Your Trovolve account was deleted.')).toBeVisible();

    const logs = join(program.data, 'logs');
    for (const log of readdirSync(logs)) expect(readFileSync(join(logs, log), 'utf8')).not.toMatch(/([Ff]irst|Second) password|jo@example\.com/);
  });

  test('signs in with Google or Apple in a tab of its own, after saying no once, and not to another account over this one', async ({ page, program, servers }) => {
    await page.goto('/');
    const window = await settings(page);
    const away = async (name: string, says: string) => {
      const [tab] = await Promise.all([page.waitForEvent('popup'), window.getByRole('button', { name: `Continue with ${name}` }).click()]);
      await expect(window.getByRole('status')).toContainText(`Sign in with ${name} in the tab that opened`);
      await tab.getByRole('link', { name: says, exact: true }).click();
      return tab;
    };

    const refused = await away('Google', 'No');
    await expect(refused.getByRole('heading', { name: 'That did not work' })).toBeVisible();
    await expect(message(page, 'Google did not sign you in. Try again, or sign in another way.')).toBeVisible();

    const [left] = await Promise.all([page.waitForEvent('popup'), window.getByRole('button', { name: 'Continue with Apple' }).click()]);
    await expect(window.getByRole('link', { name: /open Apple.s page/ })).toBeVisible();
    await accessible(page, 'Settings, signing in with Apple');
    await window.getByRole('button', { name: 'Cancel' }).click();
    await expect(window.getByRole('button', { name: 'Continue with Apple' })).toBeEnabled();
    // Finished after it was given up, it signs nothing in.
    await left.getByRole('link', { name: 'Yes, sign in' }).click();
    await expect(left.getByText('That sign-in is over. Try again.')).toBeVisible();
    expect(servers.devices.size).toBe(0);

    const tab = await away('Google', 'Yes, sign in');
    await expect(tab.getByRole('heading', { name: 'You are signed in' })).toBeVisible();
    // The message goes after a few seconds, so it is looked for first.
    await expect(message(page, 'Signed in as jo@example.com.')).toBeVisible();
    await accessible(tab, 'The page the browser ends on');
    await expect(window.getByRole('list', { name: 'Signed in on' }).getByRole('listitem')).toHaveCount(1);
    // The answer works once: the same page loaded again changes nothing.
    await tab.reload();
    await expect(tab.getByText('That sign-in is over. Try again.')).toBeVisible();

    [servers.lasting, servers.browserOpens] = [false, 'sam@example.com'];
    await page.reload();
    await settings(page);
    await window.getByRole('button', { name: 'Sign in again' }).click();
    await away('Apple', 'Yes, sign in');
    await expect(message(page, /With Apple you signed in as sam@example\.com, which is another Trovolve account/)).toBeVisible();
    await expect(window.getByText('Signed in as jo@example.com')).toBeVisible();

    const logs = join(program.data, 'logs');
    for (const log of readdirSync(logs)) expect(readFileSync(join(logs, log), 'utf8')).not.toMatch(/@example\.com|session_challenge|verifier/);
  });

  test('connects Google with another address after a code, and signs in again with either', async ({ page, program, servers }) => {
    await page.goto('/');
    const window = await signIn(page);
    [servers.fresh, servers.browserOpens] = [false, 'jo.other@example.com'];
    const google = window.getByRole('list', { name: 'Google and Apple' }).getByRole('listitem').filter({ hasText: 'Google' });
    await expect(google).toContainText('Not connected');
    await window.getByRole('button', { name: 'Connect Google' }).click();
    await expect(window.getByText(/Before Google is connected, sign in once more/)).toBeVisible();
    await accessible(page, 'Settings, signing in before connecting Google');
    await window.getByRole('button', { name: 'Email me a code' }).click();
    await window.getByLabel('Code').fill(CODE);
    const [tab] = await Promise.all([page.waitForEvent('popup'), window.getByRole('button', { name: 'Connect Google' }).click()]);
    await tab.getByRole('link', { name: 'Yes, sign in' }).click();
    await expect(tab.getByRole('heading', { name: 'Google is connected' })).toBeVisible();
    await expect(message(page, 'Google connected. It now opens this account too.')).toBeVisible();
    await expect(google).toContainText('Connected · jo.other@example.com');
    await expect(window.getByText('Signed in as jo@example.com')).toBeVisible();
    await accessible(page, 'Settings, Google connected');

    // Another address, but the same account now.
    servers.lasting = false;
    await page.reload();
    await settings(page);
    await window.getByRole('button', { name: 'Sign in again' }).click();
    const [again] = await Promise.all([page.waitForEvent('popup'), window.getByRole('button', { name: 'Continue with Google' }).click()]);
    await again.getByRole('link', { name: 'Yes, sign in' }).click();
    await expect(window.getByText('Signed in as jo.other@example.com')).toBeVisible();

    const logs = join(program.data, 'logs');
    for (const log of readdirSync(logs)) expect(readFileSync(join(logs, log), 'utf8')).not.toMatch(/@example\.com|session_challenge|verifier/);
  });

  test('deleted on another device, it says so as the person comes back to Trovolve', async ({ page, servers }) => {
    await page.goto('/');
    await signIn(page);
    // The service has just asked, so it asks again only after its ten seconds.
    await page.waitForTimeout(10_500);
    servers.devices.clear();
    await page.evaluate(() => window.dispatchEvent(new Event('focus')));
    await expect(message(page, 'This computer was signed out of your account. The account was deleted, its password was changed, or this computer was removed on another device.')).toBeVisible();
  });

  test('signed out from another device, it says so when Settings is opened', async ({ page, servers }) => {
    await page.goto('/');
    await signIn(page);
    servers.devices.clear();
    await page.reload();
    const window = await settings(page);
    await expect(message(page, 'This computer was signed out of your account. The account was deleted, its password was changed, or this computer was removed on another device.')).toBeVisible();
    await expect(window.getByLabel('Email address')).toBeVisible();
  });

  test('deleting an account with an Apple sign-in connected says how to take Trovolve off it', async ({ page, servers }) => {
    await page.goto('/');
    const window = await signIn(page);
    servers.connected.set('jo@icloud.example', 'apple');
    await window.getByRole('button', { name: 'Delete account…' }).click();
    await question(page).getByRole('button', { name: 'Delete account' }).click();
    await expect(message(page, /^Your Trovolve account was deleted\. Apple still lists Trovolve among the apps you sign in to\./)).toBeVisible();
    await expect(window.getByRole('button', { name: 'Email me a code' })).toBeVisible();
  });

  test('a sign-in over a week old is asked for again to see the devices, and to delete the account', async ({ page, servers }) => {
    await page.goto('/');
    await signIn(page);
    [servers.lasting, servers.fresh] = [false, false];
    await page.reload();
    const window = await settings(page);
    await window.getByRole('button', { name: 'Sign in again' }).click();
    await window.getByRole('button', { name: 'Email me a code' }).click();
    await window.getByLabel('Code').fill(CODE);
    await window.getByRole('button', { name: 'Sign in' }).click();
    await expect(window.getByRole('list', { name: 'Signed in on' }).getByRole('listitem')).toHaveCount(1);

    servers.fresh = false;
    await window.getByRole('button', { name: 'Delete account…' }).click();
    await accessible(page, 'The question before deleting the account');
    await question(page).getByRole('button', { name: 'Delete account' }).click();
    await window.getByRole('button', { name: 'Email me a code' }).click();
    await window.getByLabel('Code').fill(CODE);
    await window.getByRole('button', { name: 'Delete account' }).click();
    await expect(message(page, 'Your Trovolve account was deleted.')).toBeVisible();
    await expect(window.getByLabel('Email address')).toBeVisible();
    expect(servers.devices.size).toBe(0);
  });
});

test.describe('the account, on a phone or tablet', () => {
  test.skip(!canSignIn, WHY_NOT);

  test('buying a plan has the person sign in first, and turns on the one the account has already @phone', async ({ page, servers }) => {
    await new Phone().attach(page);
    servers.plan = YEARLY;
    // The program here is a computer's, with no store: a phone's says that the person must sign in first.
    let bought = 0;
    await page.route('**/api/plan', async route => {
      const answer = await route.fetch();
      await route.fulfill({ response: answer, json: { ...await answer.json() as object, store: 'App Store', offers: [{ kind: 'yearly', price: '$29.99', amount: 29.99, currency: 'USD' }] } });
    });
    await page.route('**/api/plan/buy', async route => {
      bought++;
      await route.fulfill({ json: { outcome: 'signIn', plan: await (await page.request.get(route.request().url().replace('/buy', ''), { headers: route.request().headers() })).json() } });
    });
    await page.goto('/');
    await (await phoneSettings(page)).getByRole('button', { name: /^Trovolve Free/ }).click();
    const subscription = page.getByLabel('Subscription', { exact: true });
    await subscription.getByRole('button', { name: 'Start 7-day free trial' }).click();
    const screen = page.getByRole('dialog', { name: 'Account' });
    await expect(screen).toContainText('Sign in, and buying carries on.');
    await accessible(page, 'Account, before buying', '[role="dialog"][aria-label="Account"]');
    await screen.getByLabel('Email address').fill('jo@example.com');
    await screen.getByRole('button', { name: 'Email me a code' }).click();
    await screen.getByLabel('Code').fill(CODE);
    await screen.getByRole('button', { name: 'Sign in' }).click();
    await expect(message(page, 'Signed in. Trovolve Pro is on.')).toBeVisible();
    await expect(screen).toBeHidden();
    await expect(subscription).toContainText('RenewsDec 1, 2099');
    await accessible(page, 'Subscription, with a plan', '[aria-label="Subscription"]');
    expect(bought).toBe(1);
  });

  test('signs in with a code once another device is signed out to make room, and with Google on the page the phone opens @phone', async ({ page, program, servers, context }) => {
    await new Phone().attach(page);
    // A phone opens the page itself, so its own page is given no address; here the test goes to it.
    let google = '';
    await page.route('**/api/account/browser/start', async route => {
      const answer = await route.fetch();
      const begun = await answer.json() as { url: string };
      google = begun.url;
      await route.fulfill({ response: answer, json: { ...begun, url: null } });
    });
    for (const device of [PHONE, { ...PHONE, id: 'pad', kind: 'tablet', name: "Jo's iPad" }]) servers.devices.set(device.id, device);
    servers.full = true;
    await page.goto('/');
    const row = (await phoneSettings(page)).getByRole('button', { name: /^Trovolve account/ });
    await expect(row).toHaveText('Trovolve account Not signed in');
    await row.click();
    const screen = page.getByRole('dialog', { name: 'Account' });
    await accessible(page, 'Account, signed out', '[role="dialog"][aria-label="Account"]');
    await screen.getByLabel('Email address').fill('jo@example.com');
    await screen.getByRole('button', { name: 'Email me a code' }).click();
    await accessible(page, 'Account, the code', '[role="dialog"][aria-label="Account"]');
    await screen.getByLabel('Code').fill(CODE);
    await screen.getByRole('button', { name: 'Sign in' }).click();

    await expect(screen.getByText(/Your account is signed in on 2 phones and tablets, the most it can be\./)).toBeVisible();
    await accessible(page, 'Account, no room', '[role="dialog"][aria-label="Account"]');
    await screen.getByRole('button', { name: 'Cancel' }).click();
    await expect(screen.getByLabel('Email address')).toBeVisible();
    expect(servers.devices.size).toBe(2);

    await screen.getByRole('button', { name: 'Continue with Google' }).click();
    await expect(screen.getByRole('status')).toHaveText('Sign in with Google on the page that opened.');
    const sheet = await context.newPage();
    await sheet.goto(google);
    await sheet.getByRole('link', { name: 'Yes, sign in' }).click();
    await sheet.close();
    await screen.getByRole('button', { name: "Sign out Jo's iPad" }).click();
    await expect(message(page, "Signed out Jo's iPad. Signed in as jo@example.com.")).toBeVisible();
    await expect(screen.getByRole('list', { name: 'Signed in on' }).getByRole('listitem')).toHaveCount(2);
    expect(servers.devices.has('pad')).toBe(false);
    await accessible(page, 'Account, signed in', '[role="dialog"][aria-label="Account"]');

    await screen.getByRole('button', { name: 'Sign out…' }).click();
    const asked = page.getByRole('dialog', { name: /^Sign out on this (iPhone|iPad)\?$/ });
    // Measured once the sheet has faded in.
    await asked.evaluate(e => Promise.allSettled(e.parentElement!.getAnimations({ subtree: true }).map(a => a.finished)));
    await accessible(page, 'The question before signing out', '[role="dialog"][aria-label^="Sign out"]');
    await asked.getByRole('button', { name: 'Sign out' }).click();
    await expect(message(page, 'Signed out.')).toBeVisible();
    await screen.getByRole('button', { name: 'Back' }).click();
    await expect(row).toHaveText('Trovolve account Not signed in');
    const logs = join(program.data, 'logs');
    for (const log of readdirSync(logs)) expect(readFileSync(join(logs, log), 'utf8')).not.toMatch(/@example\.com|session_challenge|verifier/);
  });
});
