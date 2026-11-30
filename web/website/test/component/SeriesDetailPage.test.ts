import { describe, it, expect } from 'vitest';
import { mountSuspended } from '@nuxt/test-utils/runtime';
import type { components } from '#open-fetch-schemas/api';
import SeriesDetailPage from '~/components/SeriesDetailPage.vue';
import { tooltipStub } from './tooltipStub';

type Series = components['schemas']['Series'];

const series = {
    key: 's1', name: 'The Boys', description: '', releaseStatus: 'Completed', sourceIds: [], fileLibraryId: 'lib1',
    originalLanguage: 'en', coverUrl: '', authors: [], tags: [], links: [], altTitles: [], ignoreChaptersBefore: 0,
} as Series;

describe('SeriesDetailPage', () => {
    it('shows the cover at the version it is given, so a refreshed cover appears without a reload', async () => {
        const wrapper = await mountSuspended(SeriesDetailPage, { props: { series, coverVersion: 2 }, global: { stubs: tooltipStub } });

        expect(wrapper.find('img').attributes('src')).toMatch(/\?v=2$/);
    });
});
