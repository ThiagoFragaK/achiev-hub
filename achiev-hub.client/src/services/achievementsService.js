import { getJson } from './http'

export function getAchievementDetails(id) {
    return getJson(`/api/achievements/${encodeURIComponent(String(id))}/details`)
}
