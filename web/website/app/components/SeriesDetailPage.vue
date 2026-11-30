<template>
    <KenkuPage v-bind="$props">
        <template #left>
            <div class="flex flex-col gap-2">
                <div v-if="series" class="group/cover-actions relative self-center">
                    <SeriesCover :series="series" :version="cover.version.value" />
                    <UTooltip v-if="series.fileLibraryId" text="Refresh cover from the source">
                        <UButton
                            icon="i-lucide-image-down"
                            size="xs"
                            color="neutral"
                            variant="ghost"
                            aria-label="Refresh cover"
                            class="absolute top-2 right-2 bg-black/45 text-white backdrop-blur-sm hover:bg-black/70 opacity-60 transition-opacity group-hover/cover-actions:opacity-100 focus-visible:opacity-100"
                            :loading="cover.refreshing.value"
                            @click="cover.refresh" />
                    </UTooltip>
                </div>
                <USkeleton v-else class="w-[240px] h-[350px]" />
                <p v-if="series" class="font-display font-semibold text-2xl/snug text-highlighted">
                    {{ series.name }}
                    <SourceIcon v-for="m in series.sourceIds" v-bind="m" :key="m.key" />
                </p>
                <div v-if="series" class="flex flex-wrap items-center gap-2">
                    <SeriesStatusBadge :series="series" type="track" :rollup="rollup" />
                    <SeriesStatusBadge :series="series" type="release" />
                    <UBadge v-if="kind === 'comic'" color="neutral" variant="subtle" icon="i-lucide-zap">Comic</UBadge>
                </div>
                <UAlert
                    v-if="rollup?.lastError"
                    color="error"
                    variant="subtle"
                    icon="i-lucide-triangle-alert"
                    :description="rollup.lastError"
                    :actions="[{ label: 'Open queue', to: '/queue', color: 'error', variant: 'outline' }]"
                    class="mt-1" />
                <SeriesProgress v-if="series?.fileLibraryId" :series-id="series.key" class="mt-1" />
                <USkeleton v-else-if="!series" as="p" class="h-20 w-full" />
                <div v-if="series" class="flex flex-row gap-1 flex-wrap">
                    <UBadge v-for="author in series.authors" :key="author.key" variant="outline" color="neutral"
                        ><NuxtLink :to="`/series/author/${author.key}?return=${$route.fullPath}`">{{ author.name }}</NuxtLink></UBadge
                    >
                    <UBadge v-for="tag in series.tags" :key="tag" variant="outline" color="primary"
                        ><NuxtLink :to="`/series/tag/${tag}?return=${$route.fullPath}`">{{ tag }}</NuxtLink></UBadge
                    >
                    <NuxtLink v-for="link in series.links" :key="link.key" :to="link.url" external no-prefetch>
                        <UBadge variant="outline" color="secondary">{{ link.provider }}</UBadge>
                    </NuxtLink>
                </div>
                <USkeleton v-else class="w-full h-lh" />
                <MDC v-if="series" :value="series.description" class="min-h-lh grow" />
                <USkeleton v-else class="w-full h-30" />
            </div>
        </template>
        <template #actions>
            <slot name="actions" />
        </template>
        <slot />
    </KenkuPage>
</template>

<script setup lang="ts">
import type { components } from '#open-fetch-schemas/api';
import KenkuPage, { type PageProps } from '~/components/KenkuPage.vue';
type Series = components['schemas']['Series'];
type SeriesRollup = components['schemas']['SeriesRollup'];

export interface SeriesDetailPageProps extends PageProps {
    series?: Series | null;
    rollup?: SeriesRollup | null;
    kind?: SeriesKind;
}

const props = defineProps<SeriesDetailPageProps>();
const cover = useCoverRefresh(() => props.series?.key ?? '');
</script>
