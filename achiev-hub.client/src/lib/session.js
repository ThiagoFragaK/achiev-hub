import { reactive } from 'vue'

const USER_KEY = 'achiev-hub-user'

function readStoredUser() {
    const raw = localStorage.getItem(USER_KEY)
    if (!raw) return null
    try {
        return JSON.parse(raw)
    } catch {
        return null
    }
}

const state = reactive({
    user: readStoredUser(),
    /** True after bootstrapSession() finishes (success or cleared). */
    ready: false
})

export function useSession() {
    return state
}

/** @deprecated Token lives in an HttpOnly cookie; kept for API compatibility. */
export function getToken() {
    return null
}

export function getUser() {
    return state.user ?? readStoredUser()
}

export function isAuthenticated() {
    return !!getUser()
}

export function setSession({ accessToken, user }) {
    // accessToken is intentionally ignored — auth uses HttpOnly cookie only.
    void accessToken

    if (user) {
        state.user = user
        localStorage.setItem(USER_KEY, JSON.stringify(user))
    }
}

export function mergeUser(partial) {
    const next = { ...(getUser() || {}), ...partial }
    state.user = next
    localStorage.setItem(USER_KEY, JSON.stringify(next))
    return next
}

export function clearSession() {
    state.user = null
    localStorage.removeItem(USER_KEY)
    localStorage.removeItem('achiev-hub-token')
    localStorage.removeItem('achiev-hub-session')
}

/**
 * Cookie is source of truth: hydrate (or clear) local user from GET /api/me.
 * Call once before mounting the app / enabling router guards.
 */
export async function bootstrapSession() {
    try {
        const response = await fetch('/api/me', {
            method: 'GET',
            credentials: 'same-origin',
            headers: { Accept: 'application/json' }
        })

        if (response.status === 401 || response.status === 403) {
            clearSession()
            return null
        }

        if (!response.ok) {
            // Keep cached user on transient server errors; cookie may still be valid.
            return getUser()
        }

        const body = await response.json()
        const user = body?.data?.user ?? body?.user
        if (user) {
            setSession({ user })
            return user
        }

        clearSession()
        return null
    } catch {
        // Network failure — keep any cached user for offline-ish UX.
        return getUser()
    } finally {
        state.ready = true
    }
}
