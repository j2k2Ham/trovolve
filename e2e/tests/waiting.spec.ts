import type { Page } from '@playwright/test';
import { expect, message, test } from '../fixtures/app';
import { PLACES } from '../fixtures/media';
import { accessible, openOrganize, photoFiles, preview, question, suggestions, tile } from '../fixtures/screens';

const WAITING = 'Waiting for HEVC Video Extensions';

/** What Windows is said to lack: null once it lacks nothing and the photos can be read. */
type Needs = 'hevcVideoExtensions' | 'mediaFeaturePack' | 'trovolveOpenedAgain' | null;

/**
 * Stands in for a Windows without HEVC Video Extensions, as the computer running the tests may have it, or be a Mac:
 * the program's own answers, with these files said to wait, and what was matched with one that stays said to be
 * matched by its details, as nothing else could have.
 */
async function withoutHevc(page: Page, names: readonly string[], needs: () => Needs = () => 'hevcVideoExtensions') {
  const wait = (said: unknown): unknown => {
    if (Array.isArray(said)) return said.map(wait);
    if (said === null || typeof said !== 'object') return said;
    const all = Object.fromEntries(Object.entries(said).map(([key, value]) => [key, wait(value)]));
    const { keeper, members } = all as { keeper?: { fileName: string }; members?: { photo: { fileName: string } }[] };
    if (keeper && members && needs() && names.includes(keeper.fileName))
      return { ...all, members: members.map(m => (names.includes(m.photo.fileName) ? m : { ...m, match: 'byDetails', keeperReason: "The camera's own HEIC, rather than a JPEG made from it" })) };
    return 'waiting' in all && names.includes(String(all.fileName ?? all.name)) ? { ...all, waiting: needs() && 'hevc' } : all;
  };
  await page.route(url => /\/api\/(scan\/groups|organize\/(files|plan))$/.test(url.pathname), async route => {
    const response = await route.fetch();
    if (response.ok()) await route.fulfill({ response, json: wait(await response.json()) });
    else await route.fulfill({ response });
  });
  await page.route(url => url.pathname.endsWith('/api/scan/status'), async route => {
    const response = await route.fetch();
    await route.fulfill({ response, json: { ...await response.json(), waiting: [{ reason: 'hevc', count: names.length, needs: needs() }] } });
  });
}

test.describe('iPhone photos Windows cannot read yet', () => {
  test('Clean up says how many wait and where to get what they need, names it in place of each picture, and still deletes exact copies', async ({ page, photos, service }) => {
    photos.picture('Trip/IMG_0001.HEIC', { seed: 1 });
    photos.copy('Trip/IMG_0001.HEIC', 'Backup/IMG_0001 (1).HEIC');
    await service.scan(photos.root);
    await withoutHevc(page, ['IMG_0001.HEIC', 'IMG_0001 (1).HEIC']);
    const asked: string[] = [];
    page.on('request', r => { if (/\/(thumbnail|image)s?(\/|$)/.test(new URL(r.url()).pathname)) asked.push(r.url()); });
    await page.goto('/');

    await expect(page.getByText('2 iPhone photos are waiting for HEVC Video Extensions.')).toBeVisible();
    await expect(page.getByRole('link', { name: 'Get it from the Microsoft Store' })).toHaveAttribute('href', 'ms-windows-store://pdp/?ProductId=9NMZLZ57R3T7');
    const review = page.getByRole('region', { name: 'Review' });
    await expect(review.getByText(WAITING).first()).toBeVisible();
    await accessible(page, 'Clean up with photos that wait');

    await review.getByRole('button', { name: 'Compare IMG_0001.HEIC' }).first().click();
    const compare = page.getByRole('dialog', { name: /^Compare/ });
    await expect(compare.getByRole('img', { name: `IMG_0001.HEIC. ${WAITING}` }).first()).toBeVisible();
    await accessible(page, 'The compare window with photos that wait');
    await page.keyboard.press('Escape');
    // No picture of them is asked for, as there is none.
    expect(asked).toEqual([]);

    await page.getByRole('button', { name: 'Delete all duplicates' }).click();
    await question(page).getByRole('button', { name: 'Delete 1 file' }).click();
    await expect(message(page, /^Moved 1 duplicate/)).toBeVisible();
    expect(photoFiles(photos)).toHaveLength(1);
  });

  test('a JPEG made from one is matched with it by their details, the question and the message name both, and Undo brings it back', async ({ page, photos, service }) => {
    // One picture to every decoder, as only what is written beside it differs; the larger stays, as the HEIC does on such a Windows.
    photos.picture('Phone/IMG_0001.HEIC', { seed: 1, at: PLACES.butte });
    photos.picture('Backup/IMG_0001.JPG', { seed: 1 });
    const before = photoFiles(photos);
    await service.scan(photos.root);
    await withoutHevc(page, ['IMG_0001.HEIC']);
    await page.goto('/');

    const review = page.getByRole('region', { name: 'Review' });
    await expect(review.getByText('Matched by details').first()).toBeVisible();
    await expect(review.getByText("The camera's own HEIC, rather than a JPEG made from it")).toBeVisible();
    await accessible(page, 'A review of a JPEG matched by its details');
    await review.getByRole('button', { name: 'Compare IMG_0001.JPG' }).first().click();
    const compare = page.getByRole('dialog', { name: /^Compare IMG_0001\.JPG/ });
    await expect(compare.getByText('The HEIC has not been read here, so the two were matched by what the files say of themselves.')).toBeVisible();
    await page.keyboard.press('Escape');

    await review.getByRole('button', { name: /^Delete this duplicate/ }).click();
    await expect(question(page)).toContainText('IMG_0001.JPG');
    await expect(question(page)).toContainText('IMG_0001.HEIC');
    await question(page).getByRole('button', { name: /^Delete/ }).click();
    await expect(message(page, /IMG_0001\.JPG.*IMG_0001\.HEIC/)).toBeVisible();
    expect(photoFiles(photos)).toEqual(['Phone/IMG_0001.HEIC']);
    await page.getByRole('button', { name: 'Undo' }).click();
    await expect.poll(() => photoFiles(photos)).toEqual(before);
    await expect(review.getByText('Matched by details').first()).toBeVisible();
  });

  test('on an N edition Clean up says to add the Media Feature Pack first, then to open Trovolve again, and once they can be read, that they can', async ({ page, photos, service }) => {
    photos.picture('IMG_0001.HEIC', { seed: 1 });
    photos.copy('IMG_0001.HEIC', 'Backup/IMG_0001.HEIC');
    await service.scan(photos.root);
    let needs: Needs = 'mediaFeaturePack';
    await withoutHevc(page, ['IMG_0001.HEIC'], () => needs);
    await page.goto('/');
    await expect(page.getByText(/^1 iPhone photo is waiting for HEVC Video Extensions\. This edition of Windows needs its Media Feature Pack first/)).toBeVisible();
    await expect(page.getByRole('link', { name: 'Get it from the Microsoft Store' })).toHaveCount(0);

    await expect(page.getByRole('button', { name: 'Read it now' })).toHaveCount(0);

    needs = 'trovolveOpenedAgain';
    await page.reload();
    await expect(page.getByText('1 iPhone photo is waiting for HEVC Video Extensions, which are installed now. Close Trovolve and open it again to read it.')).toBeVisible();
    await expect(page.getByRole('button', { name: 'Read it now' })).toHaveCount(0);

    needs = null;
    await page.reload();
    await expect(page.getByText('1 iPhone photo can be read now.')).toBeVisible();
    await expect(page.getByText(WAITING)).toHaveCount(0);
    await expect(page.getByRole('button', { name: 'Read it now' })).toBeEnabled();
  });

  test('Read them now says what is still missing, then reads only those that wait, with Stop, and says how many were read', async ({ page, photos, service }) => {
    photos.picture('IMG_0001.HEIC', { seed: 1 });
    photos.copy('IMG_0001.HEIC', 'Backup/IMG_0001.HEIC');
    await service.scan(photos.root);
    let needs: Needs = 'hevcVideoExtensions';
    let reading: 'not yet' | 'running' | 'stopped' = 'not yet';
    await withoutHevc(page, ['IMG_0001.HEIC'], () => needs);
    const id = 'reading-1';
    const progress = () => ({
      instanceId: id, startedUtc: '2026-12-25T12:00:00Z', completedUtc: reading === 'stopped' ? '2026-12-25T12:01:00Z' : null, primaryTotal: 40, primaryProcessed: 10, secondaryTotal: 0, secondaryProcessed: 0,
      primaryPercent: 25, secondaryPercent: 0, overallPercent: 25, secondsLeft: 90, recent: [], picturesRead: 10,
    });
    await page.route(url => url.pathname.endsWith('/api/scan/waiting'), route => {
      if (needs === null) reading = 'running';
      return route.fulfill({ status: needs === null ? 202 : 200, json: { instanceId: needs === null ? id : null, needs } });
    });
    await page.route(url => url.pathname.endsWith(`/api/scan/progress/${id}`), route => route.fulfill({ json: progress() }));
    await page.route(url => url.pathname.endsWith(`/api/scan/stop/${id}`), route => { reading = 'stopped'; return route.fulfill({ status: 204 }); });
    await page.goto('/');

    await page.getByRole('button', { name: 'Read it now' }).click();
    await expect(message(page, /^HEVC Video Extensions are not installed yet, so nothing was read/)).toBeVisible();
    await expect(page.getByRole('region', { name: 'Review' })).toBeVisible();

    // Installed since the page last asked: the same button reads them.
    needs = null;
    await page.getByRole('button', { name: 'Read it now' }).click();
    await expect(page.getByRole('heading', { name: 'Reading your iPhone photos' })).toBeVisible();
    await expect(page.getByLabel('Reading progress')).toContainText('10 of 40 photos');
    await expect(page.getByRole('region', { name: 'Review' })).toHaveCount(0);
    await accessible(page, 'Reading the photos that waited');

    await page.getByRole('button', { name: 'Stop' }).click();
    // How many still wait is counted as the line above the results counts them, not taken from how far the reading had got.
    await expect(message(page, 'Stopped. 10 iPhone photos read, 1 still waiting.')).toBeVisible();
    await expect(page.getByText('1 iPhone photo can be read now.')).toBeVisible();
    await expect(page.getByRole('region', { name: 'Review' })).toBeVisible();
  });

  test('asked of the program itself, Read them now reads what a scan left waiting and no other file, or says what this computer lacks', async ({ page, photos, service }) => {
    photos.picture('IMG_0001.HEIC', { seed: 1 });
    photos.copy('IMG_0001.HEIC', 'Backup/IMG_0001.HEIC');
    await service.scan(photos.root);
    // What this computer really lacks: GitHub's Windows Server has no HEVC Video Extensions, and nothing can be read there.
    const { needs } = await service.post<{ needs: Needs }>('scan/waiting');
    // Only what is said of the first scan is stood in for; the reading is the program's own, which finds that none waits.
    let said = false;
    await page.route(url => url.pathname.endsWith('/api/scan/status'), async route => {
      const response = await route.fetch();
      await route.fulfill({ response, json: { ...await response.json(), ...(said ? {} : { waiting: [{ reason: 'hevc', count: 1, needs: null }] }) } });
    });
    page.on('request', r => { if (r.url().endsWith('/api/scan/waiting')) said = true; });
    await page.goto('/');
    await page.getByRole('button', { name: 'Read it now' }).click();
    await expect(message(page, needs === null ? 'No iPhone photos were read.' : /so nothing was read/)).toBeVisible();
    await expect(page.getByRole('region', { name: 'Review' })).toBeVisible();
    await expect(page.getByText(/can be read now/)).toHaveCount(0);
    expect(photoFiles(photos)).toHaveLength(2);
  });

  test('Organize names what they need on their tiles and in a preview, and still sorts them by place', async ({ page, photos }) => {
    photos.picture('IMG_0001.HEIC', { seed: 1, at: PLACES.butte });
    photos.picture('IMG_0002.JPG', { seed: 2, at: PLACES.butte });
    await withoutHevc(page, ['IMG_0001.HEIC']);
    await openOrganize(page, photos.root);
    await expect(tile(page, 'IMG_0001.HEIC').getByText(WAITING)).toBeVisible();
    await expect(tile(page, 'IMG_0002.JPG').getByText(WAITING)).toHaveCount(0);
    await accessible(page, 'Organize with a photo that waits');
    await suggestions(page).getByRole('button', { name: 'Preview Butte' }).click();
    // Told apart from its neighbour by the title every size of tile has, as the smallest shows only "HEVC".
    await expect(preview(page).getByTitle(WAITING)).toHaveCount(1);
    await expect(preview(page).getByRole('button', { name: 'Move 2 files' })).toBeEnabled();
    await accessible(page, 'The preview with a photo that waits');
  });
});
