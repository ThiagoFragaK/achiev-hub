<template>
    <div class="min-vh-100 d-flex align-items-center justify-content-center px-3 py-5">
        <div class="w-100" style="max-width: 28rem">
            <div class="text-center mb-4">
                <img
                    src="/assets/achievHub-logo2.png"
                    alt="Achievements Hub"
                    class="img-fluid"
                    style="max-height: 4rem"
                />
            </div>

            <hr class="mb-4 text-primary opacity-100" />

            <div v-if="readyMessage" class="alert alert-success py-2" role="status">
                {{ readyMessage }}
            </div>

            <form @submit.prevent="onLogin">
                <div class="mb-3">
                    <label class="form-label fw-semibold" for="steamId"> Steam ID </label>
                    <input
                        id="steamId"
                        v-model="steamId"
                        type="text"
                        name="steamId"
                        autocomplete="username"
                        class="form-control"
                        :class="{ 'is-invalid': steamIdError }"
                        :aria-invalid="steamIdError"
                        :disabled="isLoading || isLoadingSteam"
                    />
                    <div
                        v-if="steamIdError"
                        class="invalid-feedback d-block text-center"
                        role="alert"
                    >
                        Required
                    </div>
                </div>

                <div class="mb-2">
                    <label class="form-label fw-semibold" for="password"> Password </label>
                    <input
                        id="password"
                        v-model="password"
                        type="password"
                        name="password"
                        autocomplete="current-password"
                        class="form-control"
                        :class="{ 'is-invalid': !!loginError }"
                        :disabled="isLoading || isLoadingSteam"
                    />
                </div>

                <div class="mb-4 text-end">
                    <RouterLink
                        :to="{ name: 'forgot-password' }"
                        class="small"
                        :class="{ 'pe-none text-secondary': isLoading || isLoadingSteam }"
                    >
                        Forgot password?
                    </RouterLink>
                </div>

                <div v-if="loginError" class="alert alert-danger py-2" role="alert">
                    {{ loginError }}
                </div>

                <div class="d-grid mb-3">
                    <div class="row g-2">
                        <div class="col-12">
                            <button 
                                type="submit" 
                                class="btn btn-primary btn-md w-100" 
                                :disabled="isLoading || isLoadingSteam"
                            >
                                {{ isLoading ? 'Logging in…' : 'Login' }}
                            </button>
                        </div>
                        <div class="col-12">
                            <button
                                type="button"
                                class="btn btn-info btn-md w-100"
                                :disabled="isLoading || isLoadingSteam"
                                @click="onSteamLogin"
                            >
                                <img
                                    src="/assets/steam-logo.png"
                                    alt=""
                                    width="15"
                                    height="15"
                                    aria-hidden="true"
                                />
                                {{ isLoadingSteam ? 'Logging in…' : 'Steam Login' }}
                            </button>
                        </div>
                    </div>
                    <div class="row g-2 mt-2">
                        <div class="col-12">
                            <button
                                type="button"
                                class="btn btn-sm btn-secondary w-100"
                                :disabled="isLoading || isLoadingSteam"
                                @click="onRegister"
                            >
                                Register
                            </button>
                        </div>
                    </div>
                </div>
            </form>

            <div v-if="isDevelopment" class="text-center">
                <RouterLink to="/style-guide" class="small text-secondary">
                    Style Guide
                </RouterLink>
            </div>
        </div>
    </div>
</template>

<script>
import {
    beginSteamOpenIdLogin,
    exchangeSteamOpenIdCode,
    login
} from '@/services/authService'

export default {
    name: 'LoginComponent',
    data() {
        return {
            isDevelopment: false,
            steamId: '',
            password: '',
            steamIdError: false,
            loginError: '',
            readyMessage: '',
            isLoading: false,
            isLoadingSteam: false
        }
    },
    async mounted() {
        if (this.$route.query.ready === '1') {
            this.readyMessage = 'Your library is ready. You can log in now.'
        }
        if (this.$route.query.reset === '1') {
            this.readyMessage = 'Password updated. You can log in with your new password.'
        }
        if (typeof this.$route.query.steamId === 'string') {
            this.steamId = this.$route.query.steamId
        }
        if (typeof this.$route.query.steam_error === 'string') {
            this.loginError = this.$route.query.steam_error
        }
        if (typeof this.$route.query.steam_code === 'string') {
            this.isLoadingSteam = true
            try {
                await exchangeSteamOpenIdCode(this.$route.query.steam_code)
                this.redirectAfterLogin()
            } catch (error) {
                this.loginError = error.body?.message || error.message || 'Steam login failed'
            } finally {
                this.isLoadingSteam = false
            }
        }
    },
    methods: {
        onRegister() {
            this.$router.push('/register')
        },
        onSteamLogin() {
            this.isLoadingSteam = true
            beginSteamOpenIdLogin()
        },
        redirectAfterLogin() {
            const redirect =
                typeof this.$route.query.redirect === 'string' ? this.$route.query.redirect : '/'
            this.$router.push(redirect)
        },
        async onLogin() {
            this.steamIdError = !this.steamId.trim()
            this.loginError = ''
            if (this.steamIdError) return

            this.isLoading = true
            try {
                await login(this.steamId.trim(), this.password)
                this.redirectAfterLogin()
            } catch (error) {
                this.loginError = error.body?.message || error.message || 'Login failed'
            } finally {
                this.isLoading = false
            }
        }
    }
}
</script>
