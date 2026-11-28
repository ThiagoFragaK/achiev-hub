import { beforeEach, describe, expect, it, vi } from 'vitest'

function createMemoryStorage() {
    const store = new Map()
    return {
        getItem: (key) => (store.has(key) ? store.get(key) : null),
        setItem: (key, value) => {
            store.set(String(key), String(value))
        },
        removeItem: (key) => {
            store.delete(key)
        },
        clear: () => {
            store.clear()
        }
    }
}

vi.mock('vue', async () => {
    const actual = await vi.importActual('vue')
    return {
        ...actual,
        reactive: (value) => value
    }
})

describe('session', () => {
    beforeEach(() => {
        vi.resetModules()
        vi.unstubAllGlobals()
        vi.stubGlobal('localStorage', createMemoryStorage())
    })

    it('setSession stores user and isAuthenticated reflects it', async () => {
        const session = await import('./session.js')
        expect(session.isAuthenticated()).toBe(false)

        session.setSession({ user: { id: 1, email: 'a@b.c', steamId: '1' } })

        expect(session.isAuthenticated()).toBe(true)
        expect(session.getUser()).toEqual({ id: 1, email: 'a@b.c', steamId: '1' })
        expect(JSON.parse(localStorage.getItem('achiev-hub-user'))).toEqual({
            id: 1,
            email: 'a@b.c',
            steamId: '1'
        })
        expect(session.getToken()).toBeNull()
    })

    it('clearSession removes profile and legacy token keys', async () => {
        localStorage.setItem('achiev-hub-token', 'stale')
        localStorage.setItem('achiev-hub-session', 'stale')
        const session = await import('./session.js')
        session.setSession({ user: { id: 2 } })
        session.clearSession()

        expect(session.getUser()).toBeNull()
        expect(localStorage.getItem('achiev-hub-user')).toBeNull()
        expect(localStorage.getItem('achiev-hub-token')).toBeNull()
        expect(localStorage.getItem('achiev-hub-session')).toBeNull()
    })

    it('bootstrapSession hydrates from /api/me', async () => {
        vi.stubGlobal(
            'fetch',
            vi.fn().mockResolvedValue({
                ok: true,
                status: 200,
                json: async () => ({ user: { id: 9, email: 'me@hub.test' } })
            })
        )

        const session = await import('./session.js')
        const user = await session.bootstrapSession()

        expect(user).toEqual({ id: 9, email: 'me@hub.test' })
        expect(session.getUser()).toEqual({ id: 9, email: 'me@hub.test' })
        expect(session.useSession().ready).toBe(true)
        expect(fetch).toHaveBeenCalledWith(
            '/api/me',
            expect.objectContaining({ credentials: 'same-origin' })
        )
    })

    it('bootstrapSession clears on 401', async () => {
        localStorage.setItem('achiev-hub-user', JSON.stringify({ id: 3 }))
        vi.stubGlobal(
            'fetch',
            vi.fn().mockResolvedValue({
                ok: false,
                status: 401,
                json: async () => ({})
            })
        )

        const session = await import('./session.js')
        const user = await session.bootstrapSession()

        expect(user).toBeNull()
        expect(session.getUser()).toBeNull()
    })
})
