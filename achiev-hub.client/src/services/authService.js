import { deleteJson, getJson, postJson } from '@/services/http'
import { clearSession, setSession } from '@/lib/session'
import { getPlayer } from '@/services/playersService'

async function attachSteamProfile(user) {
    const steamId = user?.steamId?.trim()
    if (!steamId) {
        return user
    }

    try {
        const player = await getPlayer(steamId)
        return {
            ...user,
            personaName: player?.personaName || user.personaName,
            avatar: player?.avatarFull || player?.avatar || user.avatar
        }
    } catch {
        return user
    }
}

export async function login(steamId, password) {
    const response = await postJson('/api/login', { steamId, password })
    const data = response?.data
    if (!data?.user) {
        throw new Error(response?.message || 'Login failed')
    }

    setSession({ user: data.user })
    const user = await attachSteamProfile(data.user)
    setSession({ user })
    return { ...data, user }
}

export async function getRegistrationOptions() {
    return getJson('/api/register/options')
}

export async function validateSteam(steamId) {
    return postJson('/api/register/validate-steam', { steamId })
}

export async function sendVerification(email, steamId) {
    return postJson('/api/register/send-verification', { email, steamId })
}

export async function confirmCode(email, code) {
    return postJson('/api/register/confirm-code', { email, code })
}

export async function sendPasswordResetCode(email, steamId) {
    return postJson('/api/password-reset/send-code', { email, steamId })
}

export async function confirmPasswordResetCode(email, steamId, code) {
    return postJson('/api/password-reset/confirm-code', { email, steamId, code })
}

export async function resetPassword({ steamId, email, password, passwordResetToken }) {
    return postJson('/api/password-reset/reset', {
        steamId,
        email,
        password,
        passwordResetToken
    })
}

export async function register({ steamId, email, password, emailVerifiedToken }) {
    const response = await postJson('/api/register', {
        steamId,
        email,
        password,
        emailVerifiedToken
    })
    const data = response?.data
    if (!data?.user) {
        throw new Error(response?.message || 'Registration failed')
    }

    setSession({ user: data.user })
    const user = await attachSteamProfile(data.user)
    setSession({ user })
    return { ...data, user }
}

export async function logout() {
    try {
        await postJson('/api/logout', {})
    } catch {
        // Always clear local session even if revoke fails.
    } finally {
        clearSession()
    }
}

export async function deleteAccount() {
    await deleteJson('/api/me')
    clearSession()
}

export function beginSteamOpenIdLogin() {
    window.location.assign('/api/auth/steam')
}

export async function exchangeSteamOpenIdCode(code) {
    const response = await postJson('/api/auth/steam/exchange', { code })
    const data = response?.data
    if (!data?.user) {
        throw new Error(response?.message || 'Steam login failed')
    }

    setSession({ user: data.user })
    const user = await attachSteamProfile(data.user)
    setSession({ user })
    return { ...data, user }
}
