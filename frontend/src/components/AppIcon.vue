<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { getIconUrl } from '../api'

const props = defineProps<{
  username: string
  appId: number
  appName: string
}>()

const failed = ref(false)

watch(
  () => [props.username, props.appId],
  () => { failed.value = false },
)

const initial = computed(() => {
  const value = props.appName.trim()
  return value ? [...value][0].toLocaleUpperCase() : '·'
})

const fallbackStyle = computed(() => {
  let hash = 0
  for (const char of props.appName) hash = (hash * 31 + char.codePointAt(0)!) >>> 0
  return {
    background: `linear-gradient(135deg, hsl(${hash % 360} 55% 42%), hsl(${(hash + 42) % 360} 62% 28%))`,
  }
})
</script>

<template>
  <span
    class="inline-flex shrink-0 items-center justify-center overflow-hidden rounded text-[0.58em] font-bold text-white shadow-sm"
    :style="failed || !appId ? fallbackStyle : undefined"
    :title="appName"
    aria-hidden="true"
  >
    <img
      v-if="!failed && appId"
      :src="getIconUrl(username, appId)"
      class="h-full w-full object-contain"
      alt=""
      @error="failed = true"
    >
    <span v-else>{{ initial }}</span>
  </span>
</template>
