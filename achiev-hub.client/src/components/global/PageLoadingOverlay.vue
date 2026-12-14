<template>
    <div
        v-if="show"
        class="page-loading-overlay"
        :class="{ 'page-loading-overlay--fixed': fixed }"
        role="status"
        aria-live="polite"
        aria-busy="true"
    >
        <div class="page-loading-overlay__content">
            <LoadingComponent :color="color" />
            <p v-if="message" class="page-loading-overlay__message mb-0">{{ message }}</p>
        </div>
    </div>
</template>

<script>
import LoadingComponent from '@/components/global/LoadingComponent.vue'

export default {
    name: 'PageLoadingOverlay',
    components: {
        LoadingComponent
    },
    props: {
        show: {
            type: Boolean,
            default: false
        },
        message: {
            type: String,
            default: ''
        },
        color: {
            type: String,
            default: 'primary'
        },
        fixed: {
            type: Boolean,
            default: false
        }
    }
}
</script>

<style scoped>
.page-loading-overlay {
    position: absolute;
    inset: 0;
    z-index: 20;
    display: flex;
    align-items: center;
    justify-content: center;
    background: rgba(0, 0, 0, 0.6);
}

.page-loading-overlay--fixed {
    position: fixed;
    z-index: 2000;
}

.page-loading-overlay__content {
    display: flex;
    flex-direction: column;
    align-items: center;
    gap: 0.75rem;
    padding: 1rem;
}

.page-loading-overlay__message {
    color: #fff;
    font-size: 0.95rem;
}
</style>
