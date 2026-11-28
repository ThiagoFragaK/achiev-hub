import { beforeEach, describe, expect, it, vi } from 'vitest'

const clearSession = vi.fn()
const push = vi.fn()

vi.mock('@/lib/session', () => ({
    clearSession: (...args) => clearSession(...args)
}))

vi.mock('@/router', () => ({
    default: {
        currentRoute: { value: { name: 'home', fullPath: '/games' } },
        push: (...args) => push(...args)
    }
}))

describe('http', () => {
    beforeEach(() => {
        clearSession.mockReset()
        push.mockReset()
        vi.unstubAllGlobals()
        vi.resetModules()
    })

    it('toQuery omits empty values', async () => {
        const { toQuery } = await import('./http.js')
        expect(toQuery({ a: 1, b: '', c: null, d: undefined, e: 'x' })).toBe('?a=1&e=x')
        expect(toQuery({})).toBe('')
    })

    it('getJson returns parsed JSON on success', async () => {
        vi.stubGlobal(
            'fetch',
            vi.fn().mockResolvedValue({
                ok: true,
                status: 200,
                json: async () => ({ items: [1] })
            })
        )

        const { getJson } = await import('./http.js')
        await expect(getJson('/api/games')).resolves.toEqual({ items: [1] })
        expect(fetch).toHaveBeenCalledWith(
            '/api/games',
            expect.objectContaining({ credentials: 'same-origin' })
        )
    })

    it('throws HttpError with ProblemDetails detail', async () => {
        vi.stubGlobal(
            'fetch',
            vi.fn().mockResolvedValue({
                ok: false,
                status: 400,
                text: async () => JSON.stringify({ detail: 'Bad input', title: 'Bad Request' })
            })
        )

        const { getJson, HttpError } = await import('./http.js')
        await expect(getJson('/api/x')).rejects.toMatchObject({
            name: 'HttpError',
            status: 400,
            message: 'Bad input'
        })
        await expect(getJson('/api/x')).rejects.toBeInstanceOf(HttpError)
    })

    it('clears session and redirects on 401 outside auth endpoints', async () => {
        vi.stubGlobal(
            'fetch',
            vi.fn().mockResolvedValue({
                ok: false,
                status: 401,
                text: async () => JSON.stringify({ message: 'Unauthorized' })
            })
        )

        const { getJson } = await import('./http.js')
        await expect(getJson('/api/goals')).rejects.toMatchObject({ status: 401 })
        expect(clearSession).toHaveBeenCalled()
        expect(push).toHaveBeenCalledWith({ name: 'login', query: { redirect: '/games' } })
    })
})
