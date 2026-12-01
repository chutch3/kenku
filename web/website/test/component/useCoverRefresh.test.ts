import { describe, it, expect, vi } from 'vitest';
import { mountSuspended, registerEndpoint } from '@nuxt/test-utils/runtime';
import { defineComponent, h } from 'vue';

const job = (status: string) => ({
    key: 'j1', type: 'DownloadCover', status, failureKind: 'None', attempts: 1, maxAttempts: 5, resourceKey: 'm1',
    error: status === 'Failed' ? 'boom' : null, createdAt: '2026-11-30T00:00:00Z', scheduledFor: '2026-11-30T00:00:00Z',
    startedAt: null, finishedAt: null, progress: null, payload: '{}', priority: 0,
});

let polls: string[] = [];
registerEndpoint('/v2/Series/m1/Cover/Refresh', { method: 'POST', handler: () => job('Queued') });
registerEndpoint('/v2/JobQueue/j1', () => job(polls.shift() ?? 'Succeeded'));

let refreshedCalls = 0;
const Harness = defineComponent({
    setup() {
        const c = useCoverRefresh('m1', { intervalMs: 5, onRefreshed: () => { refreshedCalls++; } });
        return () => h('div', [
            h('button', { onClick: c.refresh }, 'go'),
            h('span', { class: 'busy' }, String(c.refreshing.value)),
        ]);
    },
});

describe('useCoverRefresh', () => {
    it('queues the refresh, waits for the job, then reloads the series', async () => {
        polls = ['Running', 'Running'];
        refreshedCalls = 0;
        const wrapper = await mountSuspended(Harness);

        await wrapper.find('button').trigger('click');

        await vi.waitFor(() => expect(refreshedCalls).toBe(1));
        expect(wrapper.find('.busy').text()).toBe('false');
        expect(polls).toEqual([]);
    });

    it('leaves the cover alone when the job fails', async () => {
        polls = ['Failed'];
        refreshedCalls = 0;
        const wrapper = await mountSuspended(Harness);

        await wrapper.find('button').trigger('click');

        await vi.waitFor(() => expect(polls).toEqual([]));
        await vi.waitFor(() => expect(wrapper.find('.busy').text()).toBe('false'));
        expect(refreshedCalls).toBe(0);
    });
});
