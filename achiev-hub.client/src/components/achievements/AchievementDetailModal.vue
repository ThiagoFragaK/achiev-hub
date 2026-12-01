<template>
    <ModalComponent
        ref="modal"
        :id="modalId"
        :title="modalTitle"
        :showSave="false"
        cancelText="Close"
        :closeOnBackdrop="true"
        :isLoading="loading"
        @cancel="onCancel"
    >
        <p v-if="error" class="alert alert-danger py-2 mb-0" role="alert">{{ error }}</p>

        <div v-else-if="loading" class="text-center py-4">
            <span class="spinner-grow spinner-grow-sm text-primary" role="status" aria-hidden="true"></span>
            <p class="text-secondary small mt-2 mb-0">Loading achievement…</p>
        </div>

        <div v-else-if="details" class="position-relative text-center">
            <div
                v-if="canAddToGoal || canRemoveFromGoal"
                class="position-absolute top-0 end-0 text-end"
                style="z-index: 1"
            >
                <button
                    v-if="canAddToGoal"
                    type="button"
                    class="btn btn-sm btn-primary"
                    :disabled="goalBusy"
                    @click="addToGoal"
                >
                    <span
                        v-if="goalBusy"
                        class="spinner-grow spinner-grow-sm me-1"
                        role="status"
                        aria-hidden="true"
                    ></span>
                    {{ goalBusy ? 'Adding…' : 'Add to goal' }}
                </button>
                <button
                    v-else-if="canRemoveFromGoal"
                    type="button"
                    class="btn btn-sm btn-outline-danger"
                    :disabled="goalBusy"
                    @click="removeFromGoal"
                >
                    <span
                        v-if="goalBusy"
                        class="spinner-grow spinner-grow-sm me-1"
                        role="status"
                        aria-hidden="true"
                    ></span>
                    {{ goalBusy ? 'Removing…' : 'Remove from goal' }}
                </button>
                <p
                    v-if="attachError"
                    class="alert alert-danger py-1 px-2 small mt-1 mb-0 text-start"
                    role="alert"
                >
                    {{ attachError }}
                </p>
            </div>

            <img
                v-if="details.icon"
                :src="details.icon"
                :alt="details.name || 'Achievement'"
                width="96"
                height="96"
                class="rounded mb-3"
            />

            <p v-if="details.description" class="mb-3">{{ details.description }}</p>
            <p v-else class="text-secondary mb-3">No description.</p>

            <div class="d-flex flex-wrap justify-content-center gap-2 mb-3">
                <span
                    class="badge"
                    :class="details.unlocked ? 'text-bg-success' : 'text-bg-secondary'"
                >
                    {{ details.unlocked ? 'Unlocked' : 'Locked' }}
                </span>
                <span
                    v-if="details.unlocked && details.unlockedAt"
                    class="badge text-bg-light border"
                >
                    {{ details.unlockedAt }}
                </span>
                <span
                    v-if="details.inActiveGoal"
                    class="badge text-bg-primary"
                >
                    In active goal
                </span>
            </div>

            <dl class="row text-start mb-0 small">
                <dt class="col-4 text-secondary">Game</dt>
                <dd class="col-8">
                    <RouterLink
                        v-if="details.appId"
                        :to="{ name: 'game-detail', params: { id: details.appId } }"
                        class="fw-medium"
                        @click="close"
                    >
                        {{ details.gameName }}
                    </RouterLink>
                    <span v-else>{{ details.gameName || '—' }}</span>
                </dd>

                <dt class="col-4 text-secondary">Global %</dt>
                <dd class="col-8">
                    <span :class="globalPercentageColorClass(details.globalPercentage)">
                        {{ formatGlobalPercentage(details.globalPercentage) }}
                    </span>
                </dd>

                <template v-if="details.inActiveGoal">
                    <dt class="col-4 text-secondary">Goal status</dt>
                    <dd class="col-8">
                        <RouterLink
                            v-if="details.activeGoalId"
                            :to="{ name: 'goals' }"
                            class="fw-medium"
                            @click="close"
                        >
                            {{ goalStatusLabel }}
                        </RouterLink>
                        <span v-else>{{ goalStatusLabel }}</span>
                    </dd>
                </template>
            </dl>
        </div>
    </ModalComponent>
</template>

<script>
import ModalComponent from '@/components/global/ModalComponent.vue'
import { getAchievementDetails } from '@/services/achievementsService'
import { attachGoalAchievements, detachGoalAchievement } from '@/services/goalsService'
import { formatGlobalPercentage, globalPercentageColorClass } from '@/lib/globalPercentage'

let modalSeq = 0

export default {
    name: 'AchievementDetailModal',
    components: {
        ModalComponent
    },
    emits: ['attached', 'detached'],
    data() {
        return {
            modalId: `achievement-detail-modal-${++modalSeq}`,
            achievementId: null,
            details: null,
            loading: false,
            goalBusy: false,
            error: '',
            attachError: '',
            requestToken: 0
        }
    },
    computed: {
        modalTitle() {
            if (this.loading) {
                return 'Achievement'
            }
            return this.details?.name || 'Achievement'
        },
        goalStatusLabel() {
            const status = this.details?.goalAchievementStatus
            if (status === 1 || status === 'Completed') {
                return 'Completed on goal'
            }
            return 'Pending on goal'
        },
        canAddToGoal() {
            return !!this.details?.activeGoalId
                && !this.details?.inActiveGoal
                && !this.details?.unlocked
        },
        canRemoveFromGoal() {
            return !!this.details?.activeGoalId
                && !!this.details?.inActiveGoal
                && Number(this.details?.activeGoalAchievementCount) > 1
        }
    },
    methods: {
        formatGlobalPercentage,
        globalPercentageColorClass,
        async open(achievementId) {
            const id = Number(achievementId)
            if (!Number.isFinite(id) || id <= 0) {
                return
            }

            this.achievementId = id
            this.details = null
            this.error = ''
            this.attachError = ''
            this.goalBusy = false
            this.loading = true
            this.$refs.modal?.open()
            await this.load(id)
        },
        close() {
            this.$refs.modal?.close()
        },
        onCancel() {
            this.requestToken += 1
            this.loading = false
            this.goalBusy = false
        },
        async load(id) {
            const token = ++this.requestToken
            this.loading = true
            this.error = ''
            try {
                const details = await getAchievementDetails(id)
                if (token !== this.requestToken) {
                    return
                }
                this.details = details
            } catch (err) {
                if (token !== this.requestToken) {
                    return
                }
                this.details = null
                this.error = err?.message || 'Failed to load achievement.'
            } finally {
                if (token === this.requestToken) {
                    this.loading = false
                }
            }
        },
        async addToGoal() {
            if (!this.canAddToGoal || this.goalBusy) {
                return
            }

            this.goalBusy = true
            this.attachError = ''
            try {
                await attachGoalAchievements(this.details.activeGoalId, [this.details.id])
                this.$emit('attached', {
                    achievementId: this.details.id,
                    goalId: this.details.activeGoalId
                })
                await this.load(this.details.id)
            } catch (err) {
                this.attachError = err?.message || 'Failed to add achievement to the goal.'
            } finally {
                this.goalBusy = false
            }
        },
        async removeFromGoal() {
            if (!this.canRemoveFromGoal || this.goalBusy) {
                return
            }

            this.goalBusy = true
            this.attachError = ''
            try {
                await detachGoalAchievement(this.details.activeGoalId, this.details.id)
                this.$emit('detached', {
                    achievementId: this.details.id,
                    goalId: this.details.activeGoalId
                })
                await this.load(this.details.id)
            } catch (err) {
                this.attachError = err?.message || 'Failed to remove achievement from the goal.'
            } finally {
                this.goalBusy = false
            }
        }
    }
}
</script>
