<template>
    <div>
        <div class="d-flex flex-wrap justify-content-end align-items-center gap-2 mb-3">
            <div class="input-group input-group-sm" style="max-width: 22rem">
                <input
                    id="goal-achievement-search"
                    v-model="draftSearch"
                    type="search"
                    class="form-control"
                    placeholder="Search name or description"
                    aria-label="Search achievements by name or description"
                    :disabled="isLoading"
                    @keydown.enter.prevent="applySearch"
                />
                <button
                    type="button"
                    class="btn btn-outline-primary"
                    aria-label="Filter achievements"
                    :disabled="isLoading"
                    @click="applySearch"
                >
                    <LucideIcon icon="Search" :size="16" />
                </button>
            </div>
        </div>

        <div v-if="error" class="alert alert-danger" role="alert">{{ error }}</div>
        <TableComponent
            ref="table"
            :data="table.data"
            :columns="table.columns"
            :isLoading="isLoading"
            :pagination="table.pagination"
            :hasSelection="true"
            :disabledIds="excludeIds"
            @change-page="onPageChange"
            @selectedRows="onSelectedRows"
        >
            <template #cell-name="{ data }">
                <div class="d-flex align-items-center gap-2">
                    <img
                        :src="data.row.icon"
                        alt=""
                        width="20"
                        height="20"
                        class="rounded"
                    />
                    <button
                        v-if="achievementIdOf(data.row)"
                        type="button"
                        class="btn btn-link p-0 text-start text-decoration-none fw-medium align-baseline"
                        @click.stop="openAchievement(data.row)"
                    >
                        {{ data.row.name }}
                    </button>
                    <span v-else>{{ data.row.name }}</span>
                </div>
            </template>
            <template #cell-description="{ data }">
                {{ data.row.description }}
            </template>
            <template #cell-globalPercentage="{ data }">
                <span :class="globalPercentageColorClass(data.row.globalPercentage)">
                    {{ formatGlobalPercentage(data.row.globalPercentage) }}
                </span>
            </template>
        </TableComponent>
        <AchievementDetailModal ref="achievementDetailModal" />
    </div>
</template>

<script>
import { getSessionSteamId } from '@/lib/steam'
import { formatGlobalPercentage, globalPercentageColorClass } from '@/lib/globalPercentage'
import { getAchievements as fetchAchievements } from '@/services/gamesService'
import TableComponent from '@/components/global/TableComponent.vue'
import LucideIcon from '@/components/global/LucideIcon.vue'
import AchievementDetailModal from '@/components/achievements/AchievementDetailModal.vue'
import {
    applyPagedResult,
    createPagination,
    resetPagination
} from '@/utils/PaginationHelper'

export default {
    name: 'GoalsAchievementsTable',
    components: {
        TableComponent,
        LucideIcon,
        AchievementDetailModal
    },
    props: {
        gameId: {
            type: [Number, String],
            required: true
        },
        excludeIds: {
            type: Array,
            default: () => []
        }
    },
    emits: ['selectedRows'],
    data() {
        return {
            isLoading: false,
            error: '',
            draftSearch: '',
            appliedSearch: '',
            selectedById: {},
            table: {
                data: [],
                columns: [
                    { key: 'name', label: 'Achievement' },
                    { key: 'description', label: 'Description' },
                    { key: 'globalPercentage', label: 'Global %' }
                ],
                pagination: createPagination({ perPage: 15 })
            }
        }
    },
    computed: {
        selectedRows() {
            return Object.values(this.selectedById)
        }
    },
    watch: {
        gameId: {
            immediate: false,
            handler() {
                this.draftSearch = ''
                this.appliedSearch = ''
                this.table.pagination.currentPage = 1
                this.clearAccumulatedSelection()
                this.getAchievements()
            }
        }
    },
    methods: {
        formatGlobalPercentage,
        globalPercentageColorClass,
        achievementIdOf(row) {
            const id = Number(row?.id ?? row?.achievementId)
            return Number.isFinite(id) && id > 0 ? id : null
        },
        openAchievement(row) {
            const id = this.achievementIdOf(row)
            if (id) {
                this.$refs.achievementDetailModal?.open(id)
            }
        },
        clearAccumulatedSelection() {
            this.selectedById = {}
            this.$emit('selectedRows', [])
        },
        cleanSelection() {
            this.clearAccumulatedSelection()
            this.$refs.table?.cleanSelection?.()
        },
        emitSelection() {
            this.$emit('selectedRows', this.selectedRows)
        },
        onSelectedRows(rows) {
            const pageIdSet = new Set(
                this.table.data
                    .map((row) => Number(row.id))
                    .filter((id) => Number.isFinite(id) && id > 0)
            )
            const next = { ...this.selectedById }

            for (const id of Object.keys(next).map(Number)) {
                if (pageIdSet.has(id)) {
                    delete next[id]
                }
            }

            for (const row of rows || []) {
                const id = Number(row.id)
                if (!pageIdSet.has(id)) {
                    continue
                }
                next[id] = row
            }

            this.selectedById = next
            this.emitSelection()
        },
        restoreSelectionOnPage() {
            const table = this.$refs.table
            if (!table) {
                return
            }
            table.selectedRows = this.table.data.filter((row) => {
                const id = Number(row.id)
                return Number.isFinite(id) && id > 0 && this.selectedById[id] != null
            })
        },
        applySearch() {
            this.appliedSearch = (this.draftSearch || '').trim()
            this.table.pagination.currentPage = 1
            this.getAchievements()
        },
        async onPageChange(page) {
            this.table.pagination.currentPage = page
            await this.getAchievements()
        },
        async getAchievements() {
            const steamId = getSessionSteamId()
            const gameId = this.gameId
            if (!steamId) {
                this.error = 'Steam ID is missing from your session.'
                this.table.data = []
                return
            }
            if (!gameId) {
                this.error = 'Game id is missing.'
                return
            }

            this.isLoading = true
            this.error = ''
            try {
                const result = await fetchAchievements(
                    steamId,
                    gameId,
                    this.table.pagination.currentPage,
                    this.table.pagination.perPage,
                    {
                        name: this.appliedSearch,
                        status: 'locked',
                        sort: 'name',
                        global: 'all'
                    }
                )
                this.table.data = applyPagedResult(this.table.pagination, result)
            } catch {
                this.error = 'Failed to load achievements.'
                this.table.data = []
                resetPagination(this.table.pagination)
            } finally {
                this.isLoading = false
                await this.$nextTick()
                this.restoreSelectionOnPage()
            }
        }
    },
    async created() {
        await this.getAchievements()
    }
}
</script>
