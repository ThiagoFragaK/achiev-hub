<template>
    <nav
        class="app-navbar navbar navbar-expand-lg navbar-dark bg-dark border-bottom border-primary border-2"
    >
        <div class="container">
            <RouterLink to="/" class="navbar-brand py-0">
                <img src="/assets/achievHub-logo2.png" alt="Achievements Hub" height="40" />
            </RouterLink>

            <button
                class="navbar-toggler"
                type="button"
                data-bs-toggle="collapse"
                data-bs-target="#appNavbar"
                aria-controls="appNavbar"
                aria-expanded="false"
                aria-label="Toggle navigation"
            >
                <span class="navbar-toggler-icon" />
            </button>

            <div id="appNavbar" class="collapse navbar-collapse">
                <ul class="navbar-nav mx-auto mb-2 mb-lg-0 text-uppercase small fw-medium">
                    <li v-for="link in links" :key="link.to" class="nav-item">
                        <RouterLink
                            :to="link.to"
                            class="nav-link"
                            :class="{ active: isActive(link.name) }"
                        >
                            {{ link.label }}
                        </RouterLink>
                    </li>
                </ul>

                <div ref="userMenu" class="navbar-user dropdown">
                    <button
                        class="btn btn-link text-decoration-none text-white dropdown-toggle d-flex align-items-center gap-2"
                        :class="{ show: isUserMenuOpen }"
                        type="button"
                        :aria-expanded="isUserMenuOpen"
                        aria-label="User menu"
                        @click="toggleUserMenu"
                    >
                        <span class="small fw-medium">{{ displayName }}</span>
                        <span
                            class="d-inline-block rounded border bg-secondary overflow-hidden"
                            style="width: 2.25rem; height: 2.25rem"
                            aria-hidden="true"
                        >
                            <img
                                v-if="avatar"
                                :src="avatar"
                                alt=""
                                class="w-100 h-100 object-fit-cover"
                            />
                        </span>
                    </button>
                    <ul
                        class="dropdown-menu dropdown-menu-end"
                        :class="{ show: isUserMenuOpen }"
                        data-bs-popper="static"
                    >
                        <li>
                            <button
                                type="button"
                                class="dropdown-item text-danger"
                                @click="onRemoveAccount"
                            >
                                Remove account
                            </button>
                        </li>
                        <li>
                            <button type="button" class="dropdown-item text-danger" @click="logout">
                                Logout
                            </button>
                        </li>
                    </ul>
                </div>
            </div>
        </div>
    </nav>

    <div
        v-if="removeAccountError"
        class="container mt-3"
        role="alert"
    >
        <div class="alert alert-danger py-2 mb-0 d-flex justify-content-between align-items-center gap-2">
            <span>{{ removeAccountError }}</span>
            <button
                type="button"
                class="btn-close"
                aria-label="Dismiss"
                @click="removeAccountError = ''"
            />
        </div>
    </div>

    <ConfirmModal
        id="remove-account-confirm"
        ref="removeAccountModal"
        title="Remove account"
        message="This permanently deletes your account, games progress, achievements, and goals. Type DELETE to confirm."
        confirm-word="DELETE"
        confirm-prompt="Type DELETE to confirm"
        confirm-text="Remove account"
        cancel-text="Cancel"
        confirm-variant="danger"
        @confirm="confirmRemoveAccount"
    />

    <PageLoadingOverlay
        :show="isRemovingAccount"
        fixed
        color="light"
        message="Removing your account…"
    />
</template>

<script>
import ConfirmModal from '@/components/global/ConfirmModal.vue'
import PageLoadingOverlay from '@/components/global/PageLoadingOverlay.vue'
import { deleteAccount, logout } from '@/services/authService'
import { useSession, mergeUser } from '@/lib/session'
import { getPlayer } from '@/services/playersService'

export default {
    name: 'AppHeader',
    components: {
        ConfirmModal,
        PageLoadingOverlay
    },
    data() {
        return {
            isUserMenuOpen: false,
            isRemovingAccount: false,
            removeAccountError: '',
            session: useSession(),
            links: [
                { to: '/', label: 'Home', name: 'home' },
                { to: '/games', label: 'My games', name: 'games' },
                { to: '/stats', label: 'Stats', name: 'stats' },
                { to: '/calculator', label: 'Calculator', name: 'calculator' },
                { to: '/goals', label: 'Goals', name: 'goals' }
            ]
        }
    },
    computed: {
        user() {
            return this.session.user
        },
        displayName() {
            if (!this.user) return 'Guest'
            if (this.user.personaName) return this.user.personaName
            if (this.user.steamId) return this.user.steamId.slice(-4)
            return this.user.email?.split('@')[0] || 'User'
        },
        avatar() {
            return this.user?.avatar || ''
        }
    },
    watch: {
        $route() {
            this.isUserMenuOpen = false
        }
    },
    mounted() {
        document.addEventListener('click', this.onDocumentClick)
        document.addEventListener('keydown', this.onKeydown)
        this.loadSteamProfileIfNeeded()
    },
    beforeUnmount() {
        document.removeEventListener('click', this.onDocumentClick)
        document.removeEventListener('keydown', this.onKeydown)
    },
    methods: {
        isActive(name) {
            if (name === 'games') {
                return this.$route.name === 'games' || this.$route.name === 'game-detail'
            }
            if (name === 'goals') {
                return this.$route.name === 'goals' || this.$route.name === 'goals-form'
            }
            return this.$route.name === name
        },
        toggleUserMenu() {
            this.isUserMenuOpen = !this.isUserMenuOpen
        },
        onDocumentClick(event) {
            if (this.isUserMenuOpen && !this.$refs.userMenu?.contains(event.target)) {
                this.isUserMenuOpen = false
            }
        },
        onKeydown(event) {
            if (event.key === 'Escape') {
                this.isUserMenuOpen = false
            }
        },
        async loadSteamProfileIfNeeded() {
            const steamId = this.user?.steamId?.trim()
            if (!steamId || (this.user.personaName && this.user.avatar)) {
                return
            }

            try {
                const player = await getPlayer(steamId)
                mergeUser({
                    personaName: player?.personaName || this.user.personaName,
                    avatar: player?.avatarFull || player?.avatar || this.user.avatar
                })
            } catch {
                console.error('Failed to load Steam profile')
            }
        },
        onRemoveAccount() {
            this.isUserMenuOpen = false
            this.removeAccountError = ''
            this.$refs.removeAccountModal?.open()
        },
        async confirmRemoveAccount() {
            this.$refs.removeAccountModal?.close()
            this.removeAccountError = ''
            this.isRemovingAccount = true
            try {
                await deleteAccount()
                await this.$router.replace({ name: 'login' })
            } catch (err) {
                this.removeAccountError = err?.message || 'Failed to remove account.'
            } finally {
                this.isRemovingAccount = false
            }
        },
        async logout() {
            this.isUserMenuOpen = false
            await logout()
            this.$router.push({ name: 'login' })
        }
    }
}
</script>
