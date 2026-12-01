import { describe, it, expect, vi } from 'vitest';
import { mountSuspended, registerEndpoint } from '@nuxt/test-utils/runtime';
import SeriesPage from '~/pages/series/[seriesId]/index.vue';
import { tooltipStub } from './tooltipStub';

let refreshed = 0;
registerEndpoint('/v2/Series/s1', () => ({
    key: 's1', name: 'The Boys', description: '', releaseStatus: 'Completed', sourceIds: [], fileLibraryId: 'lib1',
    originalLanguage: 'en', coverUrl: '', authors: [], tags: [], links: [], altTitles: [], ignoreChaptersBefore: 0,
    coverFileName: refreshed ? 'new.jpg' : 'old.jpg',
}));
registerEndpoint('/v2/Series/s1/Cover/Refresh', {
    method: 'POST',
    handler: () => {
        refreshed++;
        return {
            key: 'j1', type: 'DownloadCover', status: 'Succeeded', failureKind: 'None', attempts: 1, maxAttempts: 5, resourceKey: 's1',
            error: null, createdAt: '2026-11-30T00:00:00Z', scheduledFor: '2026-11-30T00:00:00Z', startedAt: null, finishedAt: null,
            progress: null, payload: '{}', priority: 0,
        };
    },
});

describe('series page', () => {
    it('refreshes the cover from the toolbar and shows the new one', async () => {
        const wrapper = await mountSuspended(SeriesPage, { route: '/series/s1', global: { stubs: tooltipStub } });
        const button = await vi.waitFor(() => wrapper.get('button[aria-label="Refresh cover"]'));
        const toolbar = wrapper.get('button[aria-label="Sync now"]').element.parentElement!.parentElement!;
        expect(toolbar.contains(button.element)).toBe(true);

        await button.trigger('click');

        await vi.waitFor(() => expect(wrapper.find('.kenku-cover img').attributes('src')).toMatch(/\?v=new\.jpg$/));
        expect(refreshed).toBe(1);
    });
});
