import type { components } from '#open-fetch-schemas/api';

type QueuedJob = components['schemas']['QueuedJob'];
type JobStatus = QueuedJob['status'];

/** Friendly verbs instead of handler type names. */
export const JOB_LABELS: Record<string, string> = {
    DownloadChapter: 'Download chapter',
    SyncSeriesChapters: 'Sync chapters',
    DownloadCover: 'Download cover',
    ReconcileVolumeBundle: 'Bundle volume',
    ResolveSeriesVolumes: 'Resolve volumes',
    RefreshExternalMetadata: 'Refresh metadata',
    SendNotifications: 'Send notifications',
    Cleanup: 'Cleanup',
    PlaceChapterFile: 'Place chapter file',
    RefreshLibraries: 'Refresh libraries',
    FinalizeTorrent: 'Finalize torrent',
    VerifyDownloadState: 'Verify downloads',
    MoveData: 'Move files',
};

export const jobLabel = (job: QueuedJob) => JOB_LABELS[job.type] ?? job.type;

export const jobStatusColor = (status: JobStatus) =>
    status === 'Succeeded' ? 'success'
        : status === 'Failed' || status === 'NeedsAttention' ? 'error'
            : status === 'Running' ? 'info' : 'neutral';

const ms = (iso?: string | null) => (iso ? Date.parse(iso) : undefined);

/** Run time: finished − started for completed jobs, or live elapsed since start for a running one. */
export const jobDuration = (job: QueuedJob, now: number): string => {
    const started = ms(job.startedAt);
    if (started === undefined) return '';
    const finished = ms(job.finishedAt);
    if (finished !== undefined) return formatDuration(finished - started);
    if (job.status === 'Running') return formatDuration(now - started);
    return '';
};

export const jobWhen = (job: QueuedJob, now: number): string => {
    if (job.status === 'Running') return 'running';
    const scheduled = ms(job.scheduledFor);
    if (job.status === 'Queued' && scheduled !== undefined && scheduled > now) return `due in ${formatDuration(scheduled - now)}`;
    const finished = ms(job.finishedAt);
    if (finished !== undefined) return formatRelative(finished, now);
    const created = ms(job.createdAt);
    if (created !== undefined) return formatRelative(created, now);
    return '';
};

/** Full lifecycle on hover: queued → started → finished, plus queue wait when known. */
export const jobTimingTitle = (job: QueuedJob): string => {
    const parts = [`Queued: ${job.createdAt}`];
    if (job.startedAt) {
        parts.push(`Started: ${job.startedAt}`);
        parts.push(`Queue wait: ${formatDuration((ms(job.startedAt) ?? 0) - (ms(job.createdAt) ?? 0))}`);
    }
    if (job.finishedAt) parts.push(`Finished: ${job.finishedAt}`);
    return parts.join('\n');
};

/** Offer the chooser only when the backend parked the download needing a user pick (a multi-option
 * post) — a transient failure parks as NeedsAttention too, but must show Retry, not a phantom chooser. */
export const canChooseDownload = (job: QueuedJob) =>
    job.type === 'DownloadChapter' && job.failureKind === 'NeedsChoice';

/** "ChapterKey" is pinned server-side by DownloadChapterPayloadTests — not a guess at casing. */
export const chapterChoiceKey = (job: QueuedJob): string | undefined =>
    (JSON.parse(job.payload ?? '{}') as { ChapterKey?: string }).ChapterKey;

export type JobGroupId = 'attention' | 'running' | 'queued' | 'recent';
export interface JobGroup { id: JobGroupId; jobs: QueuedJob[]; total: number }

const time = (iso?: string | null) => ms(iso) ?? 0;
const byKey = (a: QueuedJob, b: QueuedJob) => a.key.localeCompare(b.key);

type Order = (a: QueuedJob, b: QueuedJob) => number;

/** The worker's claim order (JobReadySelection) for due jobs; jobs scheduled for later (retry backoff, staggered syncs) follow,
 * soonest first, since the worker skips them until then. */
const upNextOrder = (now: number): Order => (a, b) => {
    const waitA = Math.max(time(a.scheduledFor) - now, 0);
    const waitB = Math.max(time(b.scheduledFor) - now, 0);
    return waitA - waitB || b.priority - a.priority || time(a.createdAt) - time(b.createdAt) || byKey(a, b);
};

/** Each section's membership, order and cap — only up next and finished history are capped, so attention
 * and running rows are always actionable. */
const GROUPS: { id: JobGroupId; statuses: JobStatus[]; order: (now: number) => Order; limit?: number }[] = [
    { id: 'attention', statuses: ['NeedsAttention'], order: () => (a, b) => time(b.finishedAt ?? b.createdAt) - time(a.finishedAt ?? a.createdAt) || byKey(a, b) },
    { id: 'running', statuses: ['Running'], order: () => (a, b) => time(a.startedAt) - time(b.startedAt) || byKey(a, b) },
    { id: 'queued', statuses: ['Queued'], order: upNextOrder, limit: 50 },
    { id: 'recent', statuses: ['Succeeded', 'Failed', 'Cancelled'], order: () => (a, b) => time(b.finishedAt) - time(a.finishedAt) || byKey(a, b), limit: 100 },
];

export const groupJobs = (jobs: QueuedJob[], now: number): JobGroup[] =>
    GROUPS.flatMap(({ id, statuses, order, limit }) => {
        const members = jobs.filter((j) => statuses.includes(j.status)).sort(order(now));
        return members.length ? [{ id, jobs: members.slice(0, limit), total: members.length }] : [];
    });

export const activeJobCount = (jobs: QueuedJob[]) =>
    jobs.filter((j) => j.status === 'Running' || j.status === 'Queued').length;

export const needsAttentionCount = (jobs: QueuedJob[]) =>
    jobs.filter((j) => j.status === 'NeedsAttention').length;
