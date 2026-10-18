import { createApp } from 'vue'
import App from './presentation/App.vue'
import { router } from './presentation/router'
import './presentation/styles/tokens.css'

createApp(App).use(router).mount('#app')
