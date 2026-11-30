import type { MaybeRefOrGetter } from 'vue';

const UNFINISHED = new Set(['Queued', 'Running']);

/** Queues a series' cover refresh, polls its job, and bumps `version` once the new cover is cached. */
export function useCoverRefresh(seriesId: MaybeRefOrGetter<string>, opts: { intervalMs?: number } = {}) {
    const { $api } = useNuxtApp();
    const toast = useToast();
    const version = ref(0);
    const refreshing = ref(false);

    const refresh = async () => {
        refreshing.value = true;
        try {
            let job = await $api('/v2/Series/{SeriesId}/Cover/Refresh', { method: 'POST', path: { SeriesId: toValue(seriesId) } });
            while (UNFINISHED.has(job.status)) {
                await new Promise((resolve) => setTimeout(resolve, opts.intervalMs ?? 1000));
                job = await $api('/v2/JobQueue/{JobId}', { path: { JobId: job.key } });
            }
            if (job.status === 'Succeeded') {
                version.value++;
                toast.add({ title: 'Cover refreshed', icon: 'i-lucide-check', color: 'success', duration: 1500 });
            } else {
                toast.add({ title: 'Cover refresh failed', description: job.error ?? job.progress ?? undefined, icon: 'i-lucide-triangle-alert', color: 'error' });
            }
        } finally {
            refreshing.value = false;
        }
    };

    return { version, refreshing, refresh };
}
