import { createRouter, createWebHistory } from 'vue-router'
import { isAuthenticated } from '@/lib/session'
import Calculator from '@/pages/Calculator.vue'
import Games from '@/pages/Games.vue'
import Home from '@/pages/Home.vue'
import Login from '@/pages/Login.vue'
import MyGames from '@/pages/MyGames.vue'
import ForgotPassword from '@/pages/ForgotPassword.vue'
import Register from '@/pages/Register.vue'
import Stats from '@/pages/Stats.vue'
import Steam from '@/pages/Steam.vue'
import StyleGuide from '@/pages/StyleGuide.vue'
import Goals from '@/pages/goals/Goals.vue'
import GoalsForm from '@/pages/goals/GoalsForm.vue'

const router = createRouter({
    history: createWebHistory(),
    routes: [
        {
            path: '/login',
            name: 'login',
            component: Login,
            meta: { public: true }
        },
        {
            path: '/register',
            name: 'register',
            component: Register,
            meta: { public: true }
        },
        {
            path: '/forgot-password',
            name: 'forgot-password',
            component: ForgotPassword,
            meta: { public: true }
        },
        {
            path: '/',
            name: 'home',
            component: Home
        },
        {
            path: '/games',
            name: 'games',
            component: MyGames
        },
        {
            path: '/games/:id',
            name: 'game-detail',
            component: Games
        },
        {
            path: '/stats',
            name: 'stats',
            component: Stats
        },
        {
            path: '/goals',
            name: 'goals',
            component: Goals
        },
        {
            path: '/goals/new',
            name: 'goals-form',
            component: GoalsForm
        },
        {
            path: '/calculator',
            name: 'calculator',
            component: Calculator
        },
        {
            path: '/steam',
            name: 'steam',
            component: Steam
        },
        {
            path: '/style-guide',
            name: 'style-guide',
            component: StyleGuide
        }
    ]
})

router.beforeEach((to) => {
    // Cookie-backed session is hydrated in main.js via bootstrapSession() before mount.
    if (to.meta.public) return true
    if (!isAuthenticated()) {
        return { name: 'login', query: { redirect: to.fullPath } }
    }
    return true
})

export default router
