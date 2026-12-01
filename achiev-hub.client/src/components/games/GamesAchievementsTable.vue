<template>
    <div v-if="error" class="alert alert-danger" role="alert">{{ error }}</div>
    <TableComponent
        ref="table"
        :data="table.data"
        :columns="table.columns"
        :isLoading="isLoading"
        :pagination="table.pagination"
        :hasSelection="hasSelection"
        :disabledIds="excludeIds"
        @change-page="onPageChange"
        @selectedRows="onSelectedRows"
    >
        <template #cell-name="{ data }">
            <div class="d-flex align-items-center gap-2">
                <img
                    :src="data.row.icon"
                    alt="Achievement Icon"
                    width="20"
                    height="20"
                    class="rounded"
                >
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
        <template #cell-unlocked="{ data }">
            {{ data.row.unlocked || '-' }}
        </template>
    </TableComponent>
    <AchievementDetailModal
        ref="achievementDetailModal"
        @attached="$emit('attached', $event)"
        @detached="$emit('detached', $event)"
    />
</template>

<script>
import { getSessionSteamId } from '@/lib/steam'
import { formatGlobalPercentage, globalPercentageColorClass } from '@/lib/globalPercentage'
import { getAchievements as fetchAchievements } from '@/services/gamesService'
import TableComponent from '@/components/global/TableComponent.vue'
import AchievementDetailModal from '@/components/achievements/AchievementDetailModal.vue'
import {
    applyPagedResult,
    createPagination,
    resetPagination
} from '@/utils/PaginationHelper'

export default {
    name: 'GamesAchievementsTable',
    components: {
        TableComponent,
        AchievementDetailModal
    },
    props: {
        gameId: {
            type: [Number, String],
            required: true
        },
        filters: {
            type: Object,
            default: () => ({ name: '', status: 'locked', sort: 'unlockTime', global: 'all' })
        },
        hasSelection: {
            type: Boolean,
            default: false
        },
        excludeIds: {
            type: Array,
            default: () => []
        }
    },
    emits: ['selectedRows', 'attached', 'detached'],
    data() {
        return {
            isLoading: false,
            error: '',
            table: {
                data: [],
                columns: [
                    { key: 'name', label: 'Achievement' },
                    { key: 'description', label: 'Description' },
                    { key: 'globalPercentage', label: 'Global %' },
                    { key: 'unlocked', label: 'Unlocked' }
                ],
                pagination: createPagination({ perPage: 15 })
            }
        }
    },
    watch: {
        filters: {
            deep: true,
            handler() {
                this.table.pagination.currentPage = 1
                this.getAchievements()
            }
        },
        hasSelection(value) {
            if (!value) {
                this.cleanSelection()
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
        cleanSelection() {
            this.$refs.table?.cleanSelection?.()
            this.$emit('selectedRows', [])
        },
        onSelectedRows(rows) {
            this.$emit('selectedRows', rows)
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
                resetPagination(this.table.pagination)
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
                    this.filters
                )
                this.table.data = applyPagedResult(this.table.pagination, result)
            } catch {
                this.error = 'Steam API is unreachable.'
                this.table.data = []
                resetPagination(this.table.pagination)
            } finally {
                this.isLoading = false
            }
        }
    },
    async created() {
        await this.getAchievements()
    }
}
</script>
