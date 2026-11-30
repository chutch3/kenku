import { describe, it, expect, vi } from 'vitest';
import { mountSuspended, registerEndpoint } from '@nuxt/test-utils/runtime';
import type { components } from '#open-fetch-schemas/api';
import SeriesDetailPage from '~/components/SeriesDetailPage.vue';
import { tooltipStub } from './tooltipStub';

type Series = components['schemas']['Series'];

const job = (status: string) => ({
    key: 'j1', type: 'DownloadCover', status, failureKind: 'None', attempts: 1, maxAttempts: 5, resourceKey: 's1', error: null,
    createdAt: '2026-11-30T00:00:00Z', scheduledFor: '2026-11-30T00:00:00Z', startedAt: null, finishedAt: null, progress: null,
    payload: '{}', priority: 0,
});
let refreshed = 0;
registerEndpoint('/v2/Series/s1/Cover/Refresh', { method: 'POST', handler: () => { refreshed++; return job('Succeeded'); } });

function series(fileLibraryId: string | null): Series {
    return {
        key: 's1', name: 'The Boys', description: '', releaseStatus: 'Completed', sourceIds: [], fileLibraryId,
        originalLanguage: 'en', coverUrl: '', authors: [], tags: [], links: [], altTitles: [], ignoreChaptersBefore: 0,
    } as Series;
}

describe('SeriesDetailPage', () => {
    it('refreshes a tracked series cover and shows the new one', async () => {
        const wrapper = await mountSuspended(SeriesDetailPage, { props: { series: series('lib1') }, global: { stubs: tooltipStub } });

        refreshed = 0;
        await wrapper.get('button[aria-label="Refresh cover"]').trigger('click');

        await vi.waitFor(() => expect(wrapper.find('img').attributes('src')).toMatch(/\?v=1$/));
        expect(refreshed).toBe(1);
    });

    it('refreshes the right series when it loads after the page mounts', async () => {
        refreshed = 0;
        const wrapper = await mountSuspended(SeriesDetailPage, { props: { series: null }, global: { stubs: tooltipStub } });
        await wrapper.setProps({ series: series('lib1') });

        await wrapper.get('button[aria-label="Refresh cover"]').trigger('click');

        await vi.waitFor(() => expect(refreshed).toBe(1));
    });

    it('offers no refresh for an untracked series — it has no cached cover', async () => {
        const wrapper = await mountSuspended(SeriesDetailPage, { props: { series: series(null) }, global: { stubs: tooltipStub } });

        expect(wrapper.find('button[aria-label="Refresh cover"]').exists()).toBe(false);
    });
});
