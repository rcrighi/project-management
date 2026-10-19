import { createApp } from 'vue'
import App from './presentation/App.vue'
import { router } from './presentation/router'
import { i18n } from './presentation/i18n'
import { initTheme } from './presentation/composables/useTheme'
import './presentation/styles/tokens.css'

initTheme()
createApp(App).use(router).use(i18n).mount('#app')
