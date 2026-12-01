<template>
    <div v-if="error" class="alert alert-danger" role="alert">{{ error }}</div>
    <TableComponent
        :data="table.data"
        :columns="table.columns"
        :isLoading="table.isLoading"
        :pagination="table.pagination"
        @change-page="onPageChange"
    >
        <template #cell-name="{ data }">
            <div class="d-flex align-items-center gap-2">
                <img
                    v-if="data.row.icon"
                    :src="data.row.icon"
                    alt="Achievement Icon"
                    width="35"
                    height="35"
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
        <template #cell-gameName="{ data }">
            <RouterLink
                v-if="data.row.appId"
                :to="{ name: 'game-detail', params: { id: data.row.appId } }"
                class="fw-medium"
            >
                {{ data.row.gameName }}
            </RouterLink>
            <span v-else>{{ data.row.gameName }}</span>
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
    <AchievementDetailModal ref="achievementDetailModal" />
</template>

<script>
import { formatGlobalPercentage, globalPercentageColorClass } from '@/lib/globalPercentage'
import { getRecentAchievements } from '@/services/gamesService'
import TableComponent from '@/components/global/TableComponent.vue'
import AchievementDetailModal from '@/components/achievements/AchievementDetailModal.vue'
import {
    applyPagedResult,
    createPagination,
    resetPagination
} from '@/utils/PaginationHelper'

export default {
    name: 'RecentAchievementsTable',
    components: {
        TableComponent,
        AchievementDetailModal,
    },
    data() {
        return {
            error: '',
            table: {
                isLoading: true,
                data: [],
                columns: [
                    { key: 'name', label: 'Achievement' },
                    { key: 'gameName', label: 'Game' },
                    { key: 'globalPercentage', label: 'Global %' },
                    { key: 'unlocked', label: 'Unlocked' },
                ],
                pagination: createPagination({ perPage: 10 }),
            },
        }
    },
    methods: {
        formatGlobalPercentage,
        globalPercentageColorClass,
        achievementIdOf(row) {
            const id = Number(row?.achievementId ?? row?.id)
            return Number.isFinite(id) && id > 0 ? id : null
        },
        openAchievement(row) {
            const id = this.achievementIdOf(row)
            if (id) {
                this.$refs.achievementDetailModal?.open(id)
            }
        },
        async onPageChange(page) {
            this.table.pagination.currentPage = page
            await this.loadRecentAchievements()
        },
        async loadRecentAchievements() {
            this.table.isLoading = true
            this.error = ''
            try {
                const result = await getRecentAchievements(
                    this.table.pagination.currentPage,
                    this.table.pagination.perPage
                )
                this.table.data = applyPagedResult(this.table.pagination, result)
            } catch (err) {
                this.table.data = []
                resetPagination(this.table.pagination)
                this.error = err?.message || 'Failed to load recent achievements.'
            } finally {
                this.table.isLoading = false
            }
        },
    },
    async created() {
        await this.loadRecentAchievements()
    },
}
</script>
