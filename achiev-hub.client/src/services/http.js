import { clearSession } from '@/lib/session'
import router from '@/router'

export class HttpError extends Error {
    constructor(message, status, body) {
        super(message)
        this.name = 'HttpError'
        this.status = status
        this.body = body
    }
}

async function request(url, options = {}) {
    const headers = new Headers(options.headers || {})
    if (!headers.has('Content-Type') && options.body) {
        headers.set('Content-Type', 'application/json')
    }

    const response = await fetch(url, {
        ...options,
        headers,
        credentials: 'same-origin'
    })

    if (
        response.status === 401 &&
        !url.includes('/api/login') &&
        !url.includes('/api/register') &&
        !url.includes('/api/password-reset') &&
        !url.includes('/api/auth/steam/exchange') &&
        !url.includes('/api/me')
    ) {
        clearSession()
        if (router.currentRoute.value.name !== 'login') {
            router.push({ name: 'login', query: { redirect: router.currentRoute.value.fullPath } })
        }
    }

    if (!response.ok) {
        const text = await response.text()
        let body
        try {
            body = text ? JSON.parse(text) : null
        } catch {
            body = text
        }

        throw new HttpError(readErrorMessage(body, response.status), response.status, body)
    }

    if (response.status === 204) {
        return null
    }

    return response.json()
}

function readErrorMessage(body, status) {
    if (typeof body === 'string' && body.trim()) {
        return body
    }

    if (body && typeof body === 'object') {
        return body.message || body.detail || body.title || `Request failed with status ${status}`
    }

    return `Request failed with status ${status}`
}

export async function getJson(url) {
    return request(url)
}

export async function postJson(url, body) {
    return request(url, {
        method: 'POST',
        body: JSON.stringify(body)
    })
}

export async function putJson(url, body) {
    return request(url, {
        method: 'PUT',
        body: JSON.stringify(body)
    })
}

export async function deleteJson(url) {
    return request(url, {
        method: 'DELETE'
    })
}

export function toQuery(params) {
    const search = new URLSearchParams()

    Object.entries(params).forEach(([key, value]) => {
        if (value !== undefined && value !== null && value !== '') {
            search.set(key, String(value))
        }
    })

    const query = search.toString()
    return query ? `?${query}` : ''
}
