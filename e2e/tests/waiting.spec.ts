import type { Page } from '@playwright/test';
import { expect, message, test } from '../fixtures/app';
import { PLACES } from '../fixtures/media';
import { accessible, openOrganize, photoFiles, preview, question, suggestions, tile } from '../fixtures/screens';

const WAITING = 'Waiting for HEVC Video Extensions';

/** What Windows is said to lack: null once it lacks nothing and the next scan can read the photos. */
type Needs = 'hevcVideoExtensions' | 'mediaFeaturePack' | null;

/**
 * Stands in for a Windows without HEVC Video Extensions, as the computer running the tests may have it, or be a Mac:
 * the program's own answers, with these files said to wait.
 */
async function withoutHevc(page: Page, names: readonly string[], needs: () => Needs = () => 'hevcVideoExtensions') {
  const wait = (said: unknown): unknown => {
    if (Array.isArray(said)) return said.map(wait);
    if (said === null || typeof said !== 'object') return said;
    const all = Object.fromEntries(Object.entries(said).map(([key, value]) => [key, wait(value)]));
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

  test('on an N edition Clean up says to add the Media Feature Pack first, and once they can be read, to scan again', async ({ page, photos, service }) => {
    photos.picture('IMG_0001.HEIC', { seed: 1 });
    photos.copy('IMG_0001.HEIC', 'Backup/IMG_0001.HEIC');
    await service.scan(photos.root);
    let needs: Needs = 'mediaFeaturePack';
    await withoutHevc(page, ['IMG_0001.HEIC'], () => needs);
    await page.goto('/');
    await expect(page.getByText(/^1 iPhone photo is waiting for HEVC Video Extensions\. This edition of Windows needs its Media Feature Pack first/)).toBeVisible();
    await expect(page.getByRole('link', { name: 'Get it from the Microsoft Store' })).toHaveCount(0);

    needs = null;
    await page.reload();
    await expect(page.getByText('1 iPhone photo can be read now. Scan again to read it.')).toBeVisible();
    await expect(page.getByText(WAITING)).toHaveCount(0);
    await page.getByRole('button', { name: 'Go to the scan screen' }).click();
    await expect(page.getByRole('heading', { name: 'Find duplicate photos and videos' })).toBeVisible();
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
