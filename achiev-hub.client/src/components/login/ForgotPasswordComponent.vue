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

            <h1 class="h5 text-center mb-3">Reset password</h1>

            <form @submit.prevent="onFormSubmit">
                <div class="mb-3">
                    <label class="form-label fw-semibold" for="resetSteamId">Steam ID</label>
                    <input
                        id="resetSteamId"
                        v-model="steamId"
                        type="text"
                        class="form-control"
                        :class="{ 'is-invalid': fieldErrors.steamId }"
                        :disabled="loading || fieldsLocked"
                        autocomplete="username"
                    />
                    <div v-if="fieldErrors.steamId" class="invalid-feedback d-block">Required</div>
                </div>

                <div class="mb-3">
                    <label class="form-label fw-semibold" for="resetEmail">Email</label>
                    <input
                        id="resetEmail"
                        v-model="email"
                        type="email"
                        class="form-control"
                        :class="{ 'is-invalid': fieldErrors.email }"
                        :disabled="loading || fieldsLocked"
                        autocomplete="email"
                    />
                    <div v-if="fieldErrors.email" class="invalid-feedback d-block">Required</div>
                </div>

                <div v-if="codeSent" class="mb-3">
                    <label class="form-label fw-semibold" for="resetCode">Verification code</label>
                    <input
                        id="resetCode"
                        v-model="code"
                        type="text"
                        inputmode="numeric"
                        maxlength="8"
                        class="form-control"
                        :disabled="loading || codeVerified"
                        autocomplete="one-time-code"
                    />
                    <div class="form-text">Enter the 8-digit code sent to your email.</div>
                </div>

                <div v-if="codeVerified" class="mb-3">
                    <label class="form-label fw-semibold" for="resetPassword">New password</label>
                    <div class="position-relative">
                        <input
                            id="resetPassword"
                            v-model="password"
                            :type="showPassword ? 'text' : 'password'"
                            class="form-control pe-5"
                            :class="{ 'is-invalid': fieldErrors.password }"
                            :disabled="loading"
                            autocomplete="new-password"
                        />
                        <button
                            type="button"
                            class="btn btn-link text-secondary position-absolute top-50 end-0 translate-middle-y px-3 py-0 border-0"
                            :disabled="loading"
                            :aria-label="showPassword ? 'Hide password' : 'Show password'"
                            :aria-pressed="showPassword"
                            @click="showPassword = !showPassword"
                        >
                            <LucideIcon :icon="showPassword ? 'EyeOff' : 'Eye'" :size="18" />
                        </button>
                    </div>
                    <div class="form-text">
                        At least 12 characters, with uppercase, number, and special character.
                    </div>
                    <div v-if="fieldErrors.password" class="invalid-feedback d-block">
                        {{ fieldErrors.password }}
                    </div>
                </div>

                <div v-if="codeVerified" class="mb-3">
                    <label class="form-label fw-semibold" for="resetConfirmPassword">
                        Confirm new password
                    </label>
                    <div class="position-relative">
                        <input
                            id="resetConfirmPassword"
                            v-model="confirmPassword"
                            :type="showConfirmPassword ? 'text' : 'password'"
                            class="form-control pe-5"
                            :class="{ 'is-invalid': fieldErrors.confirmPassword }"
                            :disabled="loading"
                            autocomplete="new-password"
                        />
                        <button
                            type="button"
                            class="btn btn-link text-secondary position-absolute top-50 end-0 translate-middle-y px-3 py-0 border-0"
                            :disabled="loading"
                            :aria-label="
                                showConfirmPassword
                                    ? 'Hide confirm password'
                                    : 'Show confirm password'
                            "
                            :aria-pressed="showConfirmPassword"
                            @click="showConfirmPassword = !showConfirmPassword"
                        >
                            <LucideIcon
                                :icon="showConfirmPassword ? 'EyeOff' : 'Eye'"
                                :size="18"
                            />
                        </button>
                    </div>
                    <div v-if="fieldErrors.confirmPassword" class="invalid-feedback d-block">
                        {{ fieldErrors.confirmPassword }}
                    </div>
                </div>

                <div v-if="formError" class="alert alert-danger py-2" role="alert">
                    {{ formError }}
                </div>

                <div v-if="formSuccess" class="alert alert-success py-2" role="alert">
                    {{ formSuccess }}
                </div>

                <div class="d-grid gap-2">
                    <button
                        type="button"
                        class="btn btn-outline-secondary"
                        :disabled="loading"
                        @click="onCancel"
                    >
                        Cancel
                    </button>

                    <button
                        v-if="!codeVerified"
                        type="button"
                        class="btn btn-primary"
                        :disabled="
                            loading ||
                            (cooldownSeconds > 0 && !(codeSent && code.trim().length >= 6))
                        "
                        @click="onVerify"
                    >
                        <template v-if="codeSent && code.trim().length >= 6">Confirm code</template>
                        <template v-else-if="cooldownSeconds > 0">
                            Resend in {{ cooldownSeconds }}s
                        </template>
                        <template v-else-if="codeSent">Resend code</template>
                        <template v-else>Send reset code</template>
                    </button>

                    <button
                        v-if="codeVerified"
                        type="button"
                        class="btn btn-success"
                        :disabled="loading"
                        @click="onResetPassword"
                    >
                        {{ loading ? 'Saving…' : 'Set new password' }}
                    </button>
                </div>
            </form>
        </div>
    </div>
</template>

<script>
import {
    confirmPasswordResetCode,
    resetPassword,
    sendPasswordResetCode
} from '@/services/authService'
import LucideIcon from '@/components/global/LucideIcon.vue'
import { validatePassword } from '@/utils/PasswordHelper'

export default {
    name: 'ForgotPasswordComponent',
    components: {
        LucideIcon
    },
    data() {
        return {
            steamId: '',
            email: '',
            password: '',
            confirmPassword: '',
            showPassword: false,
            showConfirmPassword: false,
            code: '',
            codeSent: false,
            codeVerified: false,
            passwordResetToken: '',
            cooldownSeconds: 0,
            cooldownTimer: null,
            loading: false,
            formError: '',
            formSuccess: '',
            fieldErrors: {
                steamId: false,
                email: false,
                password: '',
                confirmPassword: ''
            }
        }
    },
    computed: {
        fieldsLocked() {
            return this.codeVerified
        }
    },
    beforeUnmount() {
        this.clearCooldown()
    },
    methods: {
        clearCooldown() {
            if (this.cooldownTimer) {
                clearInterval(this.cooldownTimer)
                this.cooldownTimer = null
            }
        },
        startCooldown(seconds = 60) {
            this.clearCooldown()
            this.cooldownSeconds = seconds
            this.cooldownTimer = setInterval(() => {
                if (this.cooldownSeconds <= 1) {
                    this.cooldownSeconds = 0
                    this.clearCooldown()
                    return
                }
                this.cooldownSeconds -= 1
            }, 1000)
        },
        validateIdentityFields() {
            this.fieldErrors.steamId = !this.steamId.trim()
            this.fieldErrors.email = !this.email.trim()
            return !this.fieldErrors.steamId && !this.fieldErrors.email
        },
        validatePasswordFields() {
            this.fieldErrors.password = validatePassword(this.password)

            if (!this.confirmPassword) {
                this.fieldErrors.confirmPassword = 'Required'
            } else if (this.confirmPassword !== this.password) {
                this.fieldErrors.confirmPassword = 'Passwords do not match.'
            } else {
                this.fieldErrors.confirmPassword = ''
            }

            return !this.fieldErrors.password && !this.fieldErrors.confirmPassword
        },
        onFormSubmit() {
            // Enter in inputs must not reload the page; buttons drive the flow.
        },
        onCancel() {
            this.$router.push({ name: 'login' })
        },
        async onVerify() {
            this.formError = ''
            this.formSuccess = ''

            if (this.codeVerified) return

            if (this.codeSent && this.code.trim().length >= 6) {
                await this.confirmCode()
                return
            }

            if (this.cooldownSeconds > 0) return
            if (!this.validateIdentityFields()) return

            this.loading = true
            try {
                await sendPasswordResetCode(this.email.trim(), this.steamId.trim())
                this.codeSent = true
                this.formSuccess =
                    'If that Steam ID and email match an account, a reset code was sent. Enter it below.'
                this.startCooldown(60)
            } catch (error) {
                this.formError =
                    error.body?.message ||
                    error.body?.detail ||
                    error.message ||
                    'Failed to send reset code'
                if (error.status === 429) {
                    this.startCooldown(60)
                }
            } finally {
                this.loading = false
            }
        },
        async confirmCode() {
            if (!this.code.trim()) {
                this.formError = 'Enter the verification code'
                return
            }

            this.loading = true
            this.formError = ''
            try {
                const response = await confirmPasswordResetCode(
                    this.email.trim(),
                    this.steamId.trim(),
                    this.code.trim()
                )
                const token = response?.data?.passwordResetToken
                if (!token) {
                    throw new Error(response?.message || 'Verification failed')
                }

                this.passwordResetToken = token
                this.codeVerified = true
                this.clearCooldown()
                this.cooldownSeconds = 0
                this.formSuccess = 'Code verified. Choose a new password.'
            } catch (error) {
                this.formError =
                    error.body?.message || error.message || 'Invalid verification code'
            } finally {
                this.loading = false
            }
        },
        async onResetPassword() {
            if (!this.codeVerified || !this.passwordResetToken) {
                this.formError = 'Verify the reset code first.'
                return
            }
            if (!this.validatePasswordFields()) return

            this.formError = ''
            this.formSuccess = ''
            this.loading = true
            try {
                await resetPassword({
                    steamId: this.steamId.trim(),
                    email: this.email.trim(),
                    password: this.password,
                    passwordResetToken: this.passwordResetToken
                })
                this.$router.push({ name: 'login', query: { reset: '1' } })
            } catch (error) {
                this.formError =
                    error.body?.message || error.message || 'Failed to reset password'
            } finally {
                this.loading = false
            }
        }
    }
}
</script>
