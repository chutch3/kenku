import { describe, it, expect } from 'vitest';
import {
    jobLabel, jobStatusColor, jobDuration, jobWhen, jobTimingTitle, canChooseDownload, chapterChoiceKey,
    groupJobs, activeJobCount, needsAttentionCount,
} from '~/utils/jobs';
import type { components } from '#open-fetch-schemas/api';

type QueuedJob = components['schemas']['QueuedJob'];

function job(overrides: Partial<QueuedJob> = {}): QueuedJob {
    return {
        key: 'k1', type: 'DownloadChapter', status: 'Queued', failureKind: 'None', attempts: 1, maxAttempts: 5,
        resourceKey: 'series-1', error: null, createdAt: '2026-06-06T00:00:00Z', scheduledFor: '2026-06-06T00:00:00Z',
        startedAt: null, finishedAt: null, progress: null, payload: '{"ChapterKey":"src-1"}', priority: 0, ...overrides,
    } as QueuedJob;
}

describe('jobs util', () => {
    it('maps handler types to friendly labels, passing unknowns through', () => {
        expect(jobLabel(job({ type: 'SyncSeriesChapters' }))).toBe('Sync chapters');
        expect(jobLabel(job({ type: 'SomethingNew' }))).toBe('SomethingNew');
    });

    it('colors statuses by severity', () => {
        expect(jobStatusColor('Succeeded')).toBe('success');
        expect(jobStatusColor('NeedsAttention')).toBe('error');
        expect(jobStatusColor('Failed')).toBe('error');
        expect(jobStatusColor('Running')).toBe('info');
        expect(jobStatusColor('Queued')).toBe('neutral');
    });

    it('reports run time for finished and live for running jobs', () => {
        expect(jobDuration(job({ startedAt: '2026-06-06T00:00:00Z', finishedAt: '2026-06-06T00:00:01.5Z' }), 0)).toBe('1.5s');
        const start = Date.parse('2026-06-06T00:00:00Z');
        expect(jobDuration(job({ status: 'Running', startedAt: '2026-06-06T00:00:00Z' }), start + 3000)).toBe('3.0s');
        expect(jobDuration(job({ startedAt: null }), 0)).toBe('');
    });

    it('labels when: running, due-in, finished-relative, or created-relative', () => {
        expect(jobWhen(job({ status: 'Running' }), 0)).toBe('running');
        const t = Date.parse('2026-06-06T00:00:00Z');
        expect(jobWhen(job({ status: 'Succeeded', finishedAt: '2026-06-06T00:00:00Z' }), t + 120000)).toBe('2m ago');
        expect(jobWhen(job({ status: 'Queued', scheduledFor: '2026-06-06T00:09:00Z' }), t)).toBe('due in 9m 0s');
    });

    it('builds a lifecycle timing title with queue wait', () => {
        const title = jobTimingTitle(job({ startedAt: '2026-06-06T00:00:05Z', finishedAt: '2026-06-06T00:00:10Z' }));
        expect(title).toContain('Queued:');
        expect(title).toContain('Queue wait: 5.0s');
        expect(title).toContain('Finished:');
    });

    it('offers the chooser only when a chapter download is parked needing a user pick', () => {
        expect(canChooseDownload(job({ type: 'DownloadChapter', status: 'NeedsAttention', failureKind: 'NeedsChoice' }))).toBe(true);
        // A transient failure parks the same way but isn't a choice — no chooser, just Retry.
        expect(canChooseDownload(job({ type: 'DownloadChapter', status: 'NeedsAttention', failureKind: 'None' }))).toBe(false);
        expect(canChooseDownload(job({ type: 'DownloadChapter', status: 'Running', failureKind: 'None' }))).toBe(false);
        expect(canChooseDownload(job({ type: 'ResolveSeriesVolumes', status: 'NeedsAttention', failureKind: 'NeedsChoice' }))).toBe(false);
        expect(chapterChoiceKey(job({ payload: '{"ChapterKey":"abc"}' }))).toBe('abc');
        expect(chapterChoiceKey(job({ payload: '{}' }))).toBeUndefined();
    });

    const NOW = Date.parse('2026-06-06T01:00:00Z');
    const keysByGroup = (jobs: QueuedJob[]) => groupJobs(jobs, NOW).map((g) => [g.id, g.jobs.map((j) => j.key)]);

    it('groups needs-attention, running, up next, then recent, omitting empty groups', () => {
        expect(keysByGroup([
            job({ key: 'done', status: 'Succeeded', finishedAt: '2026-06-06T00:05:00Z' }),
            job({ key: 'next', status: 'Queued' }),
            job({ key: 'stuck', status: 'NeedsAttention' }),
            job({ key: 'gone', status: 'Cancelled', finishedAt: '2026-06-06T00:04:00Z' }),
        ])).toEqual([['attention', ['stuck']], ['queued', ['next']], ['recent', ['done', 'gone']]]);
    });

    it('orders up next the way the worker claims: highest priority, then oldest, then key', () => {
        const batch = '2026-06-06T00:01:00Z';
        expect(keysByGroup([
            job({ key: 'b', createdAt: batch }),
            job({ key: 'newer', createdAt: '2026-06-06T00:02:00Z' }),
            job({ key: 'a', createdAt: batch }),
            job({ key: 'urgent', createdAt: '2026-06-06T00:09:00Z', priority: 5 }),
            job({ key: 'oldest', createdAt: '2026-06-06T00:00:00Z' }),
        ])).toEqual([['queued', ['urgent', 'oldest', 'a', 'b', 'newer']]]);
    });

    it('puts up-next jobs scheduled for later after the due ones, soonest first', () => {
        expect(keysByGroup([
            job({ key: 'later', createdAt: '2026-06-06T00:00:00Z', scheduledFor: '2026-06-06T01:20:00Z', priority: 5 }),
            job({ key: 'due', createdAt: '2026-06-06T00:30:00Z', scheduledFor: '2026-06-06T00:30:00Z' }),
            job({ key: 'sooner', createdAt: '2026-06-06T00:00:00Z', scheduledFor: '2026-06-06T01:05:00Z' }),
        ])).toEqual([['queued', ['due', 'sooner', 'later']]]);
    });

    it('orders running longest-running first, and recent by finish time not enqueue time', () => {
        expect(keysByGroup([
            job({ key: 'r-late', status: 'Running', startedAt: '2026-06-06T00:03:00Z' }),
            job({ key: 'r-early', status: 'Running', startedAt: '2026-06-06T00:01:00Z' }),
            job({ key: 'f-early', status: 'Succeeded', createdAt: '2026-06-06T00:09:00Z', finishedAt: '2026-06-06T00:10:00Z' }),
            job({ key: 'f-late', status: 'Failed', createdAt: '2026-06-06T00:00:00Z', finishedAt: '2026-06-06T00:20:00Z' }),
        ])).toEqual([['running', ['r-early', 'r-late']], ['recent', ['f-late', 'f-early']]]);
    });

    it('caps up next and recent but never hides needs-attention or running rows', () => {
        const many = (status: QueuedJob['status'], n: number) =>
            Array.from({ length: n }, (_, i) => job({ key: `${status}${i}`, status, finishedAt: '2026-06-06T00:05:00Z' }));
        const groups = groupJobs([...many('NeedsAttention', 120), ...many('Running', 60), ...many('Queued', 60), ...many('Succeeded', 115)], NOW);
        expect(groups.map((g) => [g.id, g.jobs.length, g.total])).toEqual([
            ['attention', 120, 120], ['running', 60, 60], ['queued', 50, 60], ['recent', 100, 115],
        ]);
    });

    it('counts active and needs-attention jobs', () => {
        const list = [job({ status: 'Running' }), job({ status: 'Queued' }), job({ status: 'NeedsAttention' }), job({ status: 'Succeeded' })];
        expect(activeJobCount(list)).toBe(2);
        expect(needsAttentionCount(list)).toBe(1);
    });
});
