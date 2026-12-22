<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { useRouter } from 'vue-router'
import { authStore } from '../stores/auth'

const router = useRouter()

const password = ref('')
const error = ref('')
const loading = ref(false)

async function submit() {
  if (!password.value || loading.value) return
  loading.value = true
  error.value = ''
  try {
    error.value = (await authStore.loginLocal(password.value)) ?? ''
    if (!error.value) await router.replace('/')
  } finally {
    loading.value = false
  }
}

onMounted(() => {
  if (authStore.isAuthenticated) router.replace('/')
})
</script>

<template>
  <div class="relative z-10 flex min-h-screen items-center justify-center px-6">
    <form class="glass-panel w-full max-w-sm rounded-2xl p-7" @submit.prevent="submit">
      <div class="mb-6 flex items-center gap-3">
        <span class="status-dot alive"></span>
        <div>
          <h1 class="font-display text-xl font-bold">Heartbeat</h1>
          <p class="mt-1 text-xs text-muted-foreground">输入站点访问密码</p>
        </div>
      </div>
      <input
        v-model="password"
        type="password"
        autocomplete="current-password"
        autofocus
        class="glass-control mb-3 w-full px-3 py-2.5 text-sm outline-none"
        placeholder="访问密码"
      >
      <p v-if="error" class="mb-3 text-xs text-red-300">{{ error }}</p>
      <button
        type="submit"
        class="glass-control w-full cursor-pointer px-4 py-2.5 text-sm font-medium text-primary disabled:opacity-50"
        :disabled="loading || !password"
      >{{ loading ? '验证中…' : '登录' }}</button>
      <p class="mt-4 text-center text-[11px] leading-relaxed text-muted-foreground/70">
        验证通过后仅保存加密的 HttpOnly Cookie，不在浏览器中保存密码。
      </p>
    </form>
  </div>
</template>
