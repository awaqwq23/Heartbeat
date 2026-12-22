import { ref, readonly } from 'vue'
import {
  AUTH_CLIENT_ID,
  AUTH_URL,
  base64UrlEncode,
  buildAuthorizeUrl,
  createPkcePair,
  decodeJwtPayload,
} from './oidc'

const TOKEN_KEY = 'access_token'
const REFRESH_TOKEN_KEY = 'refresh_token'
const USER_ID_KEY = 'user_id'
const USERNAME_KEY = 'username'

// PKCE 流程中间态（跨跳转存活即可，用 sessionStorage）
const VERIFIER_KEY = 'oidc_verifier'
const STATE_KEY = 'oidc_state'
const RETURN_KEY = 'oidc_return_to'

export const SINGLE_USER_ENABLED =
  ((import.meta.env.VITE_SINGLE_USER as string | undefined) ?? 'false') === 'true'
export const SINGLE_USER_USERNAME =
  (import.meta.env.VITE_SINGLE_USER_USERNAME as string | undefined) ?? 'awaqwq233'
export const LOCAL_ACCESS_ENABLED =
  ((import.meta.env.VITE_LOCAL_ACCESS as string | undefined) ?? 'false') === 'true'

const token = ref<string | null>(localStorage.getItem(TOKEN_KEY))
const refreshToken = ref<string | null>(localStorage.getItem(REFRESH_TOKEN_KEY))
const userId = ref<string | null>(localStorage.getItem(USER_ID_KEY))
const username = ref<string | null>(
  SINGLE_USER_ENABLED ? SINGLE_USER_USERNAME : LOCAL_ACCESS_ENABLED ? null : localStorage.getItem(USERNAME_KEY),
)
const localAuthenticated = ref(false)
let localInitialized = false

let refreshPromise: Promise<boolean> | null = null

function setAuth(accessToken: string, uid: string, uname?: string, refresh?: string) {
  token.value = accessToken
  userId.value = uid
  localStorage.setItem(TOKEN_KEY, accessToken)
  localStorage.setItem(USER_ID_KEY, uid)
  if (uname) {
    username.value = uname
    localStorage.setItem(USERNAME_KEY, uname)
  }
  if (refresh) {
    refreshToken.value = refresh
    localStorage.setItem(REFRESH_TOKEN_KEY, refresh)
  }
}

function clearAuth() {
  token.value = null
  refreshToken.value = null
  userId.value = null
  username.value = SINGLE_USER_ENABLED ? SINGLE_USER_USERNAME : null
  localAuthenticated.value = false
  localStorage.removeItem(TOKEN_KEY)
  localStorage.removeItem(REFRESH_TOKEN_KEY)
  localStorage.removeItem(USER_ID_KEY)
  localStorage.removeItem(USERNAME_KEY)
}

function redirectUri(): string {
  return `${window.location.origin}${import.meta.env.BASE_URL}callback`
}

async function redirectToLogin() {
  if (SINGLE_USER_ENABLED) return
  if (LOCAL_ACCESS_ENABLED) {
    window.location.href = `${import.meta.env.BASE_URL}login`
    return
  }
  const { verifier, challenge } = await createPkcePair()
  const state = base64UrlEncode(crypto.getRandomValues(new Uint8Array(16)))
  sessionStorage.setItem(VERIFIER_KEY, verifier)
  sessionStorage.setItem(STATE_KEY, state)
  sessionStorage.setItem(RETURN_KEY, window.location.pathname + window.location.search)
  window.location.href = buildAuthorizeUrl({ challenge, state, redirectUri: redirectUri() })
}

async function fetchToken(body: URLSearchParams): Promise<Record<string, unknown> | null> {
  try {
    const res = await fetch(`${AUTH_URL}/connect/token`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/x-www-form-urlencoded' },
      body,
    })
    if (!res.ok) return null
    return await res.json()
  } catch {
    return null
  }
}

/** 用回调 ?code 换令牌。成功返回登录前的路径（供跳回），失败返回 null。 */
async function handleCallback(): Promise<string | null> {
  const params = new URLSearchParams(window.location.search)
  const code = params.get('code')
  const state = params.get('state')
  const verifier = sessionStorage.getItem(VERIFIER_KEY)
  const expectedState = sessionStorage.getItem(STATE_KEY)
  const returnTo = sessionStorage.getItem(RETURN_KEY)
  sessionStorage.removeItem(VERIFIER_KEY)
  sessionStorage.removeItem(STATE_KEY)
  sessionStorage.removeItem(RETURN_KEY)

  if (!code || !state || !verifier || state !== expectedState) return null

  const data = await fetchToken(
    new URLSearchParams({
      grant_type: 'authorization_code',
      code,
      redirect_uri: redirectUri(),
      client_id: AUTH_CLIENT_ID,
      code_verifier: verifier,
    }),
  )
  if (!data) return null

  const claims = decodeJwtPayload(data.id_token as string)
  setAuth(
    data.access_token as string,
    claims.sub as string,
    claims.preferred_username as string | undefined,
    data.refresh_token as string | undefined,
  )
  window.history.replaceState({}, document.title, window.location.pathname)
  return returnTo
}

async function tryRefresh(): Promise<boolean> {
  if (LOCAL_ACCESS_ENABLED) return false
  if (!refreshToken.value) return false

  if (refreshPromise) return refreshPromise

  refreshPromise = (async () => {
    try {
      const data = await fetchToken(
        new URLSearchParams({
          grant_type: 'refresh_token',
          refresh_token: refreshToken.value!,
          client_id: AUTH_CLIENT_ID,
        }),
      )
      if (!data) return false
      // 响应可能轮换 refresh token；缺省时 setAuth 保留旧值
      setAuth(
        data.access_token as string,
        userId.value!,
        undefined,
        (data.refresh_token as string | undefined) ?? undefined,
      )
      return true
    } finally {
      refreshPromise = null
    }
  })()

  return refreshPromise
}

async function initializeLocalAccess(): Promise<boolean> {
  if (!LOCAL_ACCESS_ENABLED) return true
  if (localInitialized) return localAuthenticated.value
  try {
    const res = await fetch(`${import.meta.env.BASE_URL.replace(/\/$/, '')}/api/v1/auth/status`, {
      credentials: 'same-origin',
    })
    if (!res.ok) return false
    const data = await res.json() as { authenticated: boolean; username?: string }
    localAuthenticated.value = data.authenticated
    username.value = data.authenticated ? data.username ?? SINGLE_USER_USERNAME : null
    return localAuthenticated.value
  } catch {
    return false
  } finally {
    localInitialized = true
  }
}

async function loginLocal(password: string): Promise<string | null> {
  const res = await fetch(`${import.meta.env.BASE_URL.replace(/\/$/, '')}/api/v1/auth/login`, {
    method: 'POST',
    credentials: 'same-origin',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ password }),
  })
  if (!res.ok) return res.status === 401 ? '访问密码不正确' : '登录失败，请稍后重试'
  const data = await res.json() as { username: string }
  localAuthenticated.value = true
  localInitialized = true
  username.value = data.username
  return null
}

async function logout() {
  if (SINGLE_USER_ENABLED) return
  if (LOCAL_ACCESS_ENABLED) {
    await fetch(`${import.meta.env.BASE_URL.replace(/\/$/, '')}/api/v1/auth/logout`, {
      method: 'POST',
      credentials: 'same-origin',
    }).catch(() => undefined)
    clearAuth()
    window.location.href = import.meta.env.BASE_URL
    return
  }
  // 上游无 end-session 端点（grant 有意比 session 长寿，AuthService ADR-020），本地清除即登出
  clearAuth()
  window.location.href = import.meta.env.BASE_URL
}

export const authStore = {
  token: readonly(token),
  userId: readonly(userId),
  username: readonly(username),
  get isAuthenticated() {
    if (SINGLE_USER_ENABLED) return true
    return LOCAL_ACCESS_ENABLED ? localAuthenticated.value : token.value !== null
  },
  get isSingleUser() { return SINGLE_USER_ENABLED },
  get isLocalAccess() { return LOCAL_ACCESS_ENABLED },
  setAuth,
  clearAuth,
  redirectToLogin,
  handleCallback,
  tryRefresh,
  initializeLocalAccess,
  loginLocal,
  logout,
}
