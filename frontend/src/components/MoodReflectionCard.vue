<script setup lang="ts">
import { computed, onMounted, onUnmounted, ref, watch } from 'vue'
import {
  fetchDailyMoodReflection,
  saveMoodReflection,
  type MoodReflectionItem,
} from '../api'

const props = defineProps<{
  username: string
  deviceId: number
  deviceName: string
  selectedDate: string
  isToday: boolean
}>()

const pairingKey = computed(() => `heartbeat:mood-device:${props.username}`)
const pairedDevice = ref(Number(localStorage.getItem(pairingKey.value) ?? 0))
const paired = computed(() => pairedDevice.value === props.deviceId && props.deviceId > 0)
const items = ref<MoodReflectionItem[]>([])
const loading = ref(false)
const saving = ref(false)
const error = ref('')
const selectedWord = ref('')
const selectedThought = ref('')
const customWord = ref('')
const customThought = ref('')
const editingId = ref<number | null>(null)

const orderedItems = computed(() => [...items.value].sort((a, b) => {
  const ah = a.slotHour === 1 ? 25 : a.slotHour
  const bh = b.slotHour === 1 ? 25 : b.slotHour
  return ah - bh
}))
const history = computed(() => orderedItems.value.filter(i => i.selectedWord || i.selectedThought))
const active = computed(() => history.value.length
  ? undefined
  : [...orderedItems.value].reverse().find(i => !i.selectedWord && !i.selectedThought))
const formItem = computed(() => editingId.value == null
  ? active.value
  : items.value.find(i => i.id === editingId.value))

function clearDraft() {
  selectedWord.value = ''
  selectedThought.value = ''
  customWord.value = ''
  customThought.value = ''
}

function startEdit(item: MoodReflectionItem) {
  editingId.value = item.id
  clearDraft()
  if (item.selectedWord && item.candidateWords.includes(item.selectedWord)) {
    selectedWord.value = item.selectedWord
  } else {
    customWord.value = item.selectedWord ?? ''
  }
  if (item.selectedThought && item.candidateThoughts.includes(item.selectedThought)) {
    selectedThought.value = item.selectedThought
  } else {
    customThought.value = item.selectedThought ?? ''
  }
}

function cancelEdit() {
  editingId.value = null
  clearDraft()
}

function pairCurrentDevice() {
  localStorage.setItem(pairingKey.value, String(props.deviceId))
  pairedDevice.value = props.deviceId
  load()
}

async function load() {
  if (!props.deviceId) return
  loading.value = true
  error.value = ''
  try {
    const data = await fetchDailyMoodReflection(
      props.deviceId,
      props.selectedDate,
      props.isToday && paired.value,
    )
    items.value = data.items
    editingId.value = null
    clearDraft()
  } catch {
    error.value = '心情记录暂时无法读取'
  } finally {
    loading.value = false
  }
}

async function save() {
  if (!formItem.value || saving.value) return
  const word = customWord.value.trim() || selectedWord.value
  const thought = customThought.value.trim() || selectedThought.value
  if (!word && !thought) {
    error.value = '请至少选择或填写一个心情词/感想'
    return
  }
  saving.value = true
  error.value = ''
  try {
    await saveMoodReflection(formItem.value.id, word, thought)
    await load()
  } catch {
    error.value = '保存失败，请稍后重试'
  } finally {
    saving.value = false
  }
}

function slotLabel(hour: number) {
  return `${String(hour).padStart(2, '0')}:00`
}

let timer: ReturnType<typeof setInterval> | undefined
onMounted(() => {
  load()
  timer = setInterval(() => { if (props.isToday && paired.value) load() }, 60_000)
})
onUnmounted(() => { if (timer) clearInterval(timer) })
watch(() => [props.deviceId, props.selectedDate], load)
</script>

<template>
  <section class="glass-panel mb-5 rounded-xl p-4 sm:p-5">
    <div class="mb-4 flex flex-wrap items-start justify-between gap-3">
      <div>
        <div class="flex items-center gap-2">
          <span class="text-lg">✦</span>
          <h2 class="font-display text-base font-semibold">AI 心情回顾</h2>
        </div>
        <p class="mt-1 text-xs leading-relaxed text-muted-foreground">
          16:00、20:00、24:00，分别回顾当天 06:00 至对应时点；保存后当天不再生成新候选。
        </p>
      </div>
      <button
        v-if="isToday && !paired"
        class="glass-control cursor-pointer px-3 py-1.5 text-xs text-primary"
        @click="pairCurrentDevice"
      >这是当前电脑 · 绑定 {{ deviceName || '此设备' }}</button>
      <span v-else-if="isToday && paired" class="rounded-full bg-emerald-400/10 px-2.5 py-1 text-[11px] text-emerald-400">
        已绑定当前电脑
      </span>
    </div>

    <p v-if="error" class="mb-3 text-xs text-red-300">{{ error }}</p>

    <div
      v-if="formItem && ((isToday && paired) || editingId !== null)"
      class="rounded-xl border border-primary/20 bg-primary/5 p-4"
    >
      <div class="mb-3 flex items-center justify-between gap-3">
        <span class="font-mono text-xs text-primary">{{ slotLabel(formItem.slotHour) }}</span>
        <span class="text-[11px] text-muted-foreground">AI 只是在猜，你可以完全自定义</span>
      </div>
      <p class="mb-4 text-sm leading-relaxed text-foreground/90">{{ formItem.summary }}</p>

      <p class="mb-2 text-xs font-medium text-muted-foreground">此刻的心情</p>
      <div class="mb-3 flex flex-wrap gap-2">
        <button
          v-for="word in formItem.candidateWords"
          :key="word"
          class="rounded-full border px-3 py-1 text-xs transition-colors"
          :class="selectedWord === word ? 'border-primary bg-primary/15 text-primary' : 'border-glass-border text-muted-foreground hover:text-foreground'"
          @click="selectedWord = word; customWord = ''"
        >{{ word }}</button>
      </div>
      <input v-model="customWord" maxlength="32" class="glass-control mb-4 w-full px-3 py-2 text-xs" placeholder="或者自定义一个心情词">

      <p class="mb-2 text-xs font-medium text-muted-foreground">此刻的感想</p>
      <div class="mb-3 grid gap-2">
        <button
          v-for="thought in formItem.candidateThoughts"
          :key="thought"
          class="rounded-lg border px-3 py-2 text-left text-xs leading-relaxed transition-colors"
          :class="selectedThought === thought ? 'border-primary bg-primary/15 text-foreground' : 'border-glass-border text-muted-foreground hover:text-foreground'"
          @click="selectedThought = thought; customThought = ''"
        >{{ thought }}</button>
      </div>
      <textarea v-model="customThought" maxlength="500" rows="2" class="glass-control mb-3 w-full resize-y px-3 py-2 text-xs" placeholder="或者写下自己的感想"></textarea>
      <div class="flex gap-2">
        <button class="glass-control cursor-pointer px-4 py-2 text-xs font-medium text-primary disabled:opacity-50" :disabled="saving" @click="save">
          {{ saving ? '保存中…' : editingId !== null ? '保存修改' : '保存这次记录' }}
        </button>
        <button
          v-if="editingId !== null"
          class="glass-control cursor-pointer px-4 py-2 text-xs text-muted-foreground"
          :disabled="saving"
          @click="cancelEdit"
        >取消</button>
      </div>
    </div>

    <div v-if="history.length" class="mt-4 grid gap-3">
      <article v-for="item in history" :key="item.id" class="rounded-lg border border-glass-border/70 p-3">
        <div class="mb-2 flex items-center justify-between gap-2">
          <span class="font-mono text-[11px] text-muted-foreground">{{ slotLabel(item.slotHour) }}</span>
          <button
            class="text-[11px] text-primary hover:underline"
            @click="startEdit(item)"
          >修改</button>
        </div>
        <p class="mb-2 text-xs leading-relaxed text-muted-foreground">{{ item.summary }}</p>
        <div class="flex flex-wrap gap-2 text-xs">
          <span v-if="item.selectedWord" class="rounded-full bg-emerald-400/10 px-2.5 py-1 text-emerald-400">{{ item.selectedWord }}</span>
          <span v-if="item.selectedThought" class="rounded-lg bg-white/5 px-2.5 py-1 text-foreground/90">{{ item.selectedThought }}</span>
        </div>
      </article>
    </div>

    <p v-else-if="!loading && (!isToday || !paired || !active)" class="py-3 text-center text-xs text-muted-foreground/70">
      {{ isToday && !paired ? '绑定当前电脑后才会展示并接收 AI 候选。' : '这一天还没有保存心情记录；16:00 后才会出现当天第一组候选。' }}
    </p>
  </section>
</template>
