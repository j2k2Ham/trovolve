// Getting to the parts of the page a test is about, as a person would.
import AxeBuilder from '@axe-core/playwright';
import { expect, type Locator, type Page } from '@playwright/test';
import jpeg from 'jpeg-js';
import type { Photos } from './app';

/** The page, with Organize already knowing which folder to show, as it does once a folder has been chosen there. */
export async function openOrganize(page: Page, root: string) {
  // Set on the first visit only: a folder chosen later is remembered over it, as it is for a person.
  await page.addInitScript(folder => { if (!localStorage.getItem('trovolve-organize-root')) localStorage.setItem('trovolve-organize-root', folder); }, root);
  await page.goto('/');
  await page.getByRole('group', { name: 'Area' }).getByRole('button', { name: 'Organize' }).click();
  // Read afresh when no scan has read it: the first time, the program also loads the place names it goes by.
  await expect(page.getByLabel('Folder being organized')).toContainText(/\d+ files?/, { timeout: 60_000 });
}

/**
 * In the phone app, the tab of that name. The page is laid out as a computer's until the program has said it is the
 * phone app, so the tabs are waited for.
 */
export async function phoneTab(page: Page, name: string) {
  // An iPad's sidebar says how many beside a tab's name once it knows: "Library 2".
  await page.getByRole('navigation', { name: 'Tabs' }).getByRole('button', { name: new RegExp(`^${name}( [\\d,]+)?$`) }).click();
}

/**
 * In the phone app, Settings, from the menu: its button on the screen showing on a phone, over every tab; at the foot of the
 * sidebar or rail on a tablet, where it shows in place of the tab.
 */
export async function phoneSettings(page: Page) {
  await page.getByRole('navigation', { name: 'Tabs' }).waitFor();
  await page.getByRole('button', { name: 'Menu' }).first().click();
  await page.getByRole('menuitem', { name: 'Settings' }).click();
  return page.getByRole('dialog', { name: 'Settings' }).or(page.getByRole('region', { name: 'Settings', exact: true }));
}

/**
 * Presses a pushed screen's Back: scrolled down, its header has slid out of sight, so the screen is scrolled back to
 * the top first, as a person would.
 */
export async function pressBack(screen: Locator) {
  const back = screen.getByRole('button', { name: 'Back' }).first();
  await back.evaluate(b => b.closest('[data-scrolls]')?.scrollTo(0, 0));
  await back.click();
}

/** Puts Settings away: Back on a phone; on a tablet, the tab of that name again. */
export async function leaveSettings(page: Page, settings: Locator, isMobile: boolean, tab: string) {
  if (isMobile) await pressBack(settings);
  else await phoneTab(page, tab);
  await expect(settings).toBeHidden();
}

/**
 * In the phone app, one of Library's collections, and the screen it opens: from its tile in Library on a phone, over
 * every tab; from the sidebar or rail on a tablet, in place of the tab.
 */
export async function phoneCollection(page: Page, name: 'Trips' | 'Needs fixing' | 'Hidden', isMobile: boolean) {
  if (isMobile) await page.getByRole('region', { name: 'Library' }).getByRole('button', { name: new RegExp(`^${name},`) }).click();
  else await page.getByRole('navigation', { name: 'Tabs' }).getByRole('button', { name: new RegExp(`^${name}( [\\d,]+)?$`) }).click();
  const screen = name === 'Needs fixing' ? 'Fix dates and places' : name;
  return isMobile ? page.getByRole('dialog', { name: screen }) : page.getByRole('region', { name: screen, exact: true });
}

export const menu = async (page: Page, item: string | RegExp) => {
  await page.getByRole('button', { name: 'Menu' }).click();
  await page.getByRole('menuitem', { name: item }).click();
};

export const gallery = (page: Page) => page.getByRole('list', { name: 'Files' });

/** A file's tile in the gallery, by its name. */
export const tile = (page: Page, name: string) => gallery(page).getByRole('button', { name: new RegExp(`(^|\\s)${name.replace(/[.*+?^${}()|[\]\\]/g, '\\$&')}(\\s|$)`) });

export const suggestions = (page: Page) => page.getByRole('complementary', { name: 'Suggested folders' });

/** Drags one thing onto another as a browser does with the page's own drag and drop, which a moving mouse alone does not start here. */
export async function drag(page: Page, from: Locator, onto: Locator) {
  const carried = await page.evaluateHandle(() => new DataTransfer());
  await from.dispatchEvent('dragstart', { dataTransfer: carried });
  for (const kind of ['dragenter', 'dragover', 'drop']) await onto.dispatchEvent(kind, { dataTransfer: carried });
  await from.dispatchEvent('dragend', { dataTransfer: carried });
}

export const preview = (page: Page) => page.getByRole('dialog', { name: 'Preview' });

export const question = (page: Page) => page.getByRole('alertdialog');

/** The names in a list of files, in order. */
export async function namesIn(list: Locator): Promise<string[]> {
  return (await list.getByRole('listitem').allInnerTexts()).map(text => text.split('\n').find(line => /\.\w{3,4}$/.test(line.trim()))?.trim() ?? text);
}

/** What a test's photos folder holds now, but what Trovolve keeps for itself. */
export const photoFiles = (photos: Photos) => photos.files().filter(f => !f.includes('_Trovolve_Removed'));

/** On a narrow screen Organize shows its files or its folders, switched by these buttons; on a wide one it shows both, and this does nothing. */
export async function pane(page: Page, which: 'Files' | 'Folders') {
  const toggle = page.getByRole('group', { name: 'Files or folders' });
  if (await toggle.isVisible()) await toggle.getByRole('button', { name: new RegExp(`^${which}`) }).click();
}

/** On a phone Clean up shows the groups or one group's review; this goes back to the groups, as the person would. */
export async function allGroups(page: Page, isMobile: boolean) {
  if (isMobile) await page.getByRole('button', { name: 'All groups' }).click();
}

/**
 * Whether the map is really drawn, not only its pins: seen from further out, both land and sea are on it, in the
 * light theme's colours (app/globals.css).
 */
export async function landAndSea(map: Locator) {
  await expect(map).toHaveAttribute('data-map', 'drawn');
  for (let i = 0; i < 3; i++) await map.getByRole('button', { name: 'Zoom out' }).click();
  const near = (data: Uint8Array, at: number, [r, g, b]: readonly number[]) => Math.abs(data[at] - r) + Math.abs(data[at + 1] - g) + Math.abs(data[at + 2] - b) < 24;
  await expect.poll(async () => {
    const { data } = jpeg.decode(await map.screenshot({ type: 'jpeg', quality: 100 }), { useTArray: true });
    let land = 0, sea = 0;
    // Land is one of the skins' own colours, or its green.
    for (let i = 0; i < data.length; i += 4) {
      if (near(data, i, [0xbf, 0xd9, 0xe0])) sea++;
      else if ([[0xee, 0xf1, 0xee], [0xe6, 0xeb, 0xea], [0xdb, 0xe8, 0xda]].some(c => near(data, i, c))) land++;
    }
    return land > data.length / 80 && sea > data.length / 80;
  }, { message: 'land and sea are on the map' }).toBe(true);
}

/** Checks what is on the page against the WCAG A and AA rules a checker can find for itself, in both themes, in the phone apps' skins too; or only a part of it. */
export async function accessible(page: Page, what: string, part = 'html') {
  for (const theme of ['dark', 'light'] as const) {
    // The theme's colours change through transitions, and a screen fades in as it opens: they are measured once all that has
    // ended, never part way. What goes round for ever, as a spinner does, is not waited for.
    await page.evaluate(async light => {
      document.documentElement.classList.toggle('light', light);
      const skin = document.documentElement.dataset.skin;
      if (skin) document.documentElement.dataset.skin = skin.replace(/(dark|light)$/, light ? 'light' : 'dark');
      // Reading a style makes the browser start the transitions the new theme sets off, so they can be waited for.
      void getComputedStyle(document.documentElement).color;
      await Promise.allSettled(document.getAnimations().filter(a => a.effect?.getComputedTiming().endTime !== Infinity).map(a => a.finished));
    }, theme === 'light');
    const found = await new AxeBuilder({ page }).include(part).withTags(['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa']).analyze();
    const said = found.violations.map(v => `${v.id} (${v.impact}): ${v.help}\n${v.nodes.slice(0, 3).map(n => `  ${n.target.join(' ')}: ${n.failureSummary?.split('\n')[1]?.trim() ?? ''}`).join('\n')}`);
    expect(said, `${what}, ${theme} theme`).toEqual([]);
  }
}
