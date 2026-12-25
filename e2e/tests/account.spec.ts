import { readdirSync, readFileSync } from 'node:fs';
import { join } from 'node:path';
import type { Page } from '@playwright/test';
import { AccountServers, CODE } from '../fixtures/accounts';
import { expect, message, test as base } from '../fixtures/app';
import { accessible, menu, question } from '../fixtures/screens';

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
  // Linux, which only the checks run on, has nowhere safe to keep a sign-in; a Mac's is the Keychain of whoever runs this.
  test.skip(process.platform !== 'win32', 'The sign-in is sealed by Windows here.');

  test('signs in with an emailed code, stays signed in after a reload, removes a phone and signs out', async ({ page, program, servers }) => {
    await page.goto('/');
    const window = await settings(page);
    await accessible(page, 'Settings, signed out');
    await window.getByLabel('Email address').fill('jo@example.com');
    await window.getByLabel('Email address').press('Enter');
    await expect(window.getByRole('status')).toHaveText('Check jo@example.com for an email from Trovolve. The code in it works once, for 5 minutes.');
    await accessible(page, 'Settings, the code');
    await window.getByLabel('Code').fill('111111');
    await window.getByLabel('Code').press('Enter');
    await expect(message(page, /That is not the code we sent last/)).toBeVisible();
    await window.getByLabel('Code').fill(CODE);
    await window.getByLabel('Code').press('Enter');
    await expect(message(page, 'Signed in as jo@example.com.')).toBeVisible();
    expect(servers.codes).toEqual(['jo@example.com']);

    // Kept sealed beside the database: neither the address nor the key can be read there, nor in the log.
    const [key] = servers.devices.keys();
    const sealed = readFileSync(join(program.data, 'account.sealed'), 'latin1');
    for (const secret of ['jo@example.com', key]) expect(sealed).not.toContain(secret);
    const logs = join(program.data, 'logs');
    for (const log of readdirSync(logs)) expect(readFileSync(join(logs, log), 'utf8')).not.toContain('jo@example.com');

    servers.devices.set('phone', PHONE);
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
    expect(readdirSync(program.data)).not.toContain('account.sealed');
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
    await window.getByRole('button', { name: 'Use a password' }).click();
    await window.getByLabel('Email address').fill('jo@example.com');
    await window.getByLabel('Password', { exact: true }).fill('not that one');
    await window.getByLabel('Password', { exact: true }).press('Enter');
    await expect(message(page, /That password does not go with that email address/)).toBeVisible();
    await window.getByLabel('Password', { exact: true }).fill('First password 1!');
    await window.getByRole('button', { name: 'Sign in' }).click();
    await expect(message(page, /^Signed in as jo@example\.com\./)).toBeVisible();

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
    await accessible(tab, 'The page the browser ends on');
    await expect(message(page, 'Signed in as jo@example.com.')).toBeVisible();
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

  test('signed out from another device, it says so when Settings is opened', async ({ page, servers }) => {
    await page.goto('/');
    await signIn(page);
    servers.devices.clear();
    await page.reload();
    const window = await settings(page);
    await expect(message(page, 'This computer was signed out of your account from another device.')).toBeVisible();
    await expect(window.getByLabel('Email address')).toBeVisible();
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
