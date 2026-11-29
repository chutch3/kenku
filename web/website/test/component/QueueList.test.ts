import { describe, it, expect, beforeEach, vi } from 'vitest';
import { mountSuspended, registerEndpoint } from '@nuxt/test-utils/runtime';
import { clearNuxtData } from '#imports';
import { flushPromises } from '@vue/test-utils';
import QueueList from '~/components/QueueList.vue';

interface QueuedJob {
    key: string;
    type: string;
    status: string;
    failureKind: string;
    attempts: number;
    maxAttempts: number;
    resourceKey: string | null;
    error: string | null;
    createdAt: string;
    scheduledFor: string;
    startedAt: string | null;
    finishedAt: string | null;
    progress: string | null;
    payload: string;
    priority: number;
}

function job(overrides: Partial<QueuedJob>): QueuedJob {
    return {
        key: 'k1', type: 'DownloadChapter', status: 'Queued', failureKind: 'None', attempts: 1, maxAttempts: 5,
        resourceKey: 'series-1', error: null,
        createdAt: '2026-06-06T00:00:00Z', scheduledFor: '2026-06-06T00:00:00Z',
        startedAt: null, finishedAt: null, progress: null,
        payload: '{"ChapterKey":"src-1"}', priority: 0,
        ...overrides,
    };
}

// The queue fetch is cached by a fixed key, so reset it between tests.
beforeEach(() => clearNuxtData());

describe('QueueList', () => {
    it('offers a download chooser only on a download parked needing a user pick', async () => {
        registerEndpoint('/v2/JobQueue', () => [
            job({ key: 'a', type: 'DownloadChapter', status: 'NeedsAttention', failureKind: 'NeedsChoice', error: 'the post offers 2 downloads — choose one from the parked job in Activity' }),
            // Same status, but a transient failure (not a choice) — no chooser, just Retry.
            job({ key: 'c', type: 'DownloadChapter', status: 'NeedsAttention', failureKind: 'None', error: 'archive download failed: HTTP 503' }),
            job({ key: 'b', type: 'ResolveSeriesVolumes', status: 'NeedsAttention', error: 'boom' }),
        ]);
        const wrapper = await mountSuspended(QueueList);
        await vi.waitFor(() => expect(wrapper.text()).toContain('NeedsAttention'));

        const chooseButtons = wrapper.findAll('button').filter((b) => b.text().includes('Choose download'));
        expect(chooseButtons).toHaveLength(1);
    });

    it('lists each runtime job with its status', async () => {
        registerEndpoint('/v2/JobQueue', () => [
            job({ key: 'a', type: 'DownloadChapter', status: 'Running' }),
            job({ key: 'b', type: 'ResolveSeriesVolumes', status: 'NeedsAttention', error: 'boom' }),
        ]);

        const wrapper = await mountSuspended(QueueList);

        expect(wrapper.text()).toContain('Download chapter');
        expect(wrapper.text()).toContain('Running');
        expect(wrapper.text()).toContain('Resolve volumes');
        expect(wrapper.text()).toContain('NeedsAttention');
        expect(wrapper.text()).toContain('boom');
    });

    it('shows the series and the recorded outcome on a job row', async () => {
        registerEndpoint('/v2/JobQueue', () => [
            job({ key: 's', type: 'SyncSeriesChapters', status: 'Succeeded', resourceKey: 'series-1',
                  progress: 'connector reported 22 chapters (3 new)', finishedAt: '2026-06-06T00:01:00Z' }),
        ]);
        registerEndpoint('/v2/Series', () => [{
            key: 'series-1', name: 'Berserk', description: '', releaseStatus: 'Continuing',
            sourceIds: [], fileLibraryId: 'lib1', originalLanguage: 'en', coverUrl: '',
        }]);

        const wrapper = await mountSuspended(QueueList);

        await vi.waitFor(() => {
            expect(wrapper.text()).toContain('Sync chapters');
            expect(wrapper.text()).toContain('Berserk');
            expect(wrapper.text()).toContain('22 chapters');
        });
    });

    it('retries a NeedsAttention job via the runtime', async () => {
        registerEndpoint('/v2/JobQueue', () => [job({ key: 'needs', status: 'NeedsAttention' })]);
        let retried = false;
        registerEndpoint('/v2/JobQueue/needs/Retry', { method: 'POST', handler: () => { retried = true; return {}; } });

        const wrapper = await mountSuspended(QueueList);
        const retryButton = wrapper.findAll('button').find((b) => b.text().includes('Retry'));
        await retryButton!.trigger('click');
        await flushPromises();

        expect(retried).toBe(true);
    });

    it('surfaces a banner when jobs need attention', async () => {
        registerEndpoint('/v2/JobQueue', () => [
            job({ key: 'a', status: 'Succeeded' }),
            job({ key: 'b', status: 'NeedsAttention', error: 'boom' }),
        ]);

        const wrapper = await mountSuspended(QueueList);

        // The banner is the surfaced affordance — assert its unique copy, not the status badge text.
        expect(wrapper.text().toLowerCase()).toContain('review the error');
    });

    it('dismisses a NeedsAttention job via the runtime', async () => {
        registerEndpoint('/v2/JobQueue', () => [job({ key: 'needs', status: 'NeedsAttention' })]);
        let dismissed = false;
        registerEndpoint('/v2/JobQueue/needs/Dismiss', { method: 'POST', handler: () => { dismissed = true; return {}; } });

        const wrapper = await mountSuspended(QueueList);
        const dismissBtn = wrapper.findAll('button').find(b => b.text() === 'Dismiss');
        await dismissBtn!.trigger('click');
        await flushPromises();

        expect(dismissed).toBe(true);
    });

    it('shows how long a finished job took to run', async () => {
        registerEndpoint('/v2/JobQueue', () => [job({
            key: 'done', status: 'Succeeded',
            startedAt: '2026-06-06T00:00:00Z', finishedAt: '2026-06-06T00:00:01.5Z',
        })]);

        const wrapper = await mountSuspended(QueueList);

        expect(wrapper.text()).toContain('1.5s');
    });

    it('caps finished history to the most recent and notes the total', async () => {
        const many = Array.from({ length: 120 }, (_, i) => job({ key: `k${i}`, status: 'Succeeded' }));
        registerEndpoint('/v2/JobQueue', () => many);

        const wrapper = await mountSuspended(QueueList);

        expect(wrapper.text()).toContain('Showing 100 of 120 finished jobs');
    });

    it('groups rows under status headers in run order, so a same-time batch is not interleaved', async () => {
        const batch = '2026-06-06T00:01:00Z';
        registerEndpoint('/v2/JobQueue', () => [
            job({ key: 'done', status: 'Succeeded', createdAt: batch, finishedAt: '2026-06-06T00:05:00Z' }),
            job({ key: 'next', status: 'Queued', createdAt: batch }),
            job({ key: 'run', status: 'Running', createdAt: batch, startedAt: '2026-06-06T00:06:00Z' }),
            job({ key: 'stuck', status: 'NeedsAttention', error: 'boom', createdAt: '2026-06-01T00:00:00Z' }),
        ]);

        const wrapper = await mountSuspended(QueueList);

        expect(wrapper.findAll('h3').map((h) => h.text())).toEqual(['Needs attention · 1', 'Running · 1', 'Up next · 1', 'Recent · 1']);
    });

    it('exposes the row as a keyboard-operable button that toggles on Enter', async () => {
        registerEndpoint('/v2/JobQueue', () => [job({ key: 'needs', status: 'NeedsAttention', error: 'boom', startedAt: '2026-06-06T00:00:30Z' })]);

        const wrapper = await mountSuspended(QueueList);
        const row = wrapper.find('li > div');
        expect(row.attributes('role')).toBe('button');
        expect(row.attributes('tabindex')).toBe('0');
        expect(row.attributes('aria-expanded')).toBe('false');

        await row.trigger('keydown.enter');

        expect(wrapper.find('li > div').attributes('aria-expanded')).toBe('true');
        expect(wrapper.text()).toContain('Queued:');
    });

    it('expands a row to the full error and lifecycle, collapsed by default', async () => {
        const longError = 'chapter list request failed: HTTP 429 — the indexer is rate limiting; retry after the cooldown elapses';
        registerEndpoint('/v2/JobQueue', () => [
            job({ key: 'needs', status: 'NeedsAttention', error: longError, startedAt: '2026-06-06T00:00:30Z' }),
        ]);

        const wrapper = await mountSuspended(QueueList);

        expect(wrapper.text()).not.toContain('Queued:');

        await wrapper.find('li > div').trigger('click');

        expect(wrapper.text()).toContain('Queued:');
        const fullError = wrapper.findAll('p').find((p) => p.text() === longError);
        expect(fullError, 'untruncated error paragraph').toBeTruthy();
        expect(fullError!.classes()).not.toContain('truncate');
    });

    it('notes queued jobs beyond the up-next cap', async () => {
        registerEndpoint('/v2/JobQueue', () => Array.from({ length: 60 }, (_, i) => job({ key: `q${i}` })));

        const wrapper = await mountSuspended(QueueList);

        expect(wrapper.text()).toContain('+10 more queued');
    });

    it('shows an empty state when the queue is empty', async () => {
        registerEndpoint('/v2/JobQueue', () => []);

        const wrapper = await mountSuspended(QueueList);

        expect(wrapper.text().toLowerCase()).toContain('no jobs in the queue');
    });
});
