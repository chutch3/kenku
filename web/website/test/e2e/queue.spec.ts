import { test, expect } from '@playwright/test';

test('a NeedsAttention job shows its series, error and outcome, and can be retried', async ({ page }) => {
    let retried = false;
    await page.route('**/v2/JobQueue', (r) =>
        r.fulfill({
            json: [
                {
                    key: 'j1', type: 'SyncSeriesChapters', status: 'NeedsAttention', attempts: 5, maxAttempts: 5,
                    resourceKey: 's1', error: 'WeebCentral chapter list request was redirected to /404 — the stored series id is wrong.',
                    createdAt: '2026-06-09T10:00:00Z', scheduledFor: '2026-06-09T10:00:00Z',
                    startedAt: '2026-06-09T10:00:01Z', finishedAt: '2026-06-09T10:00:02Z', progress: null,
                },
            ],
        }));
    await page.route('**/v2/Series', (r) =>
        r.fulfill({
            json: [{
                key: 's1', name: 'I Am A Hero', description: '', releaseStatus: 'Completed',
                sourceIds: [], fileLibraryId: 'lib1', originalLanguage: 'en', coverUrl: '',
            }],
        }));
    await page.route('**/v2/Series/Rollup', (r) => r.fulfill({ json: [] }));
    await page.route('**/v2/JobQueue/j1/Retry', (r) => {
        retried = true;
        return r.fulfill({ json: {} });
    });

    await page.goto('/queue');

    await expect(page.getByText('Sync chapters')).toBeVisible();
    await expect(page.getByRole('link', { name: 'I Am A Hero' })).toBeVisible();
    await expect(page.getByText('redirected to /404')).toBeVisible();

    await page.getByRole('button', { name: 'Retry' }).click();
    await expect.poll(() => retried).toBe(true);
});

test('groups the queue by status in run order, so a same-time batch is not interleaved', async ({ page }) => {
    const batch = '2026-06-09T10:00:00Z';
    const base = { type: 'DownloadChapter', failureKind: 'None', attempts: 1, maxAttempts: 5, resourceKey: null, error: null,
        createdAt: batch, scheduledFor: batch, startedAt: null, finishedAt: null, progress: null, payload: '{}', priority: 0 };
    await page.route('**/v2/JobQueue', (r) =>
        r.fulfill({
            json: [
                { ...base, key: 'done', status: 'Succeeded', startedAt: '2026-06-09T10:01:00Z', finishedAt: '2026-06-09T10:02:00Z' },
                { ...base, key: 'next', status: 'Queued' },
                { ...base, key: 'run', status: 'Running', startedAt: '2026-06-09T10:03:00Z' },
                { ...base, key: 'stuck', status: 'NeedsAttention', error: 'boom', createdAt: '2026-06-01T00:00:00Z' },
            ],
        }));
    await page.route('**/v2/Series', (r) => r.fulfill({ json: [] }));
    await page.route('**/v2/Series/Rollup', (r) => r.fulfill({ json: [] }));

    await page.goto('/queue');

    await expect(page.locator('h3')).toHaveText(['Needs attention · 1', 'Running · 1', 'Up next · 1', 'Recent · 1']);
});
