import { computed, ref } from 'vue'

interface CheckInState {
  dates: string[]
  points: number
  streak: number
  lastDate: string | null
}

function localDate(date = new Date()): string {
  const y = date.getFullYear()
  const m = String(date.getMonth() + 1).padStart(2, '0')
  const d = String(date.getDate()).padStart(2, '0')
  return `${y}-${m}-${d}`
}

function yesterday(): string {
  const date = new Date()
  date.setDate(date.getDate() - 1)
  return localDate(date)
}

export function useDailyCheckIn(username: string) {
  const key = `heartbeat:check-in:${username}`
  const fallback: CheckInState = { dates: [], points: 0, streak: 0, lastDate: null }
  let initial = fallback
  try {
    initial = { ...fallback, ...JSON.parse(localStorage.getItem(key) ?? '{}') }
  } catch {
    initial = fallback
  }

  const state = ref<CheckInState>(initial)
  const celebrating = ref(false)
  const message = ref('')
  const today = localDate()
  const checkedToday = computed(() => state.value.dates.includes(today))
  const checkedDates = computed(() => state.value.dates)

  function checkIn() {
    if (checkedToday.value) {
      message.value = `今天已签到 · 连续 ${state.value.streak} 天`
      return
    }

    const streak = state.value.lastDate === yesterday() ? state.value.streak + 1 : 1
    const reward = streak === 1 ? 1 : streak === 2 ? 3 : streak === 3 ? 5 : 7
    state.value = {
      dates: [...new Set([...state.value.dates, today])].sort(),
      points: state.value.points + reward,
      streak,
      lastDate: today,
    }
    localStorage.setItem(key, JSON.stringify(state.value))
    message.value = `您已签到 ${streak} 天！积分 +${reward}`
    celebrating.value = false
    requestAnimationFrame(() => { celebrating.value = true })
    window.setTimeout(() => { celebrating.value = false }, 1200)
  }

  return { state, checkedToday, checkedDates, celebrating, message, checkIn }
}
