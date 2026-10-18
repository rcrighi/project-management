import { createRouter, createWebHistory } from 'vue-router'
import { container } from '@/infrastructure/di/container'
import CustomersView from '../views/CustomersView.vue'
import HomeView from '../views/HomeView.vue'
import ProjectDashboardView from '../views/ProjectDashboardView.vue'
import BoardView from '../views/BoardView.vue'
import ProjectsView from '../views/ProjectsView.vue'
import ScheduleView from '../views/ScheduleView.vue'
import ResourcesView from '../views/ResourcesView.vue'
import ProjectExpensesView from '../views/ProjectExpensesView.vue'
import ProjectNotificationsView from '../views/ProjectNotificationsView.vue'
import ProjectUpdatesView from '../views/ProjectUpdatesView.vue'
import SettingsView from '../views/SettingsView.vue'
import IaView from '../views/IaView.vue'
import LoginView from '../views/LoginView.vue'
import ProjectSettingsView from '../views/ProjectSettingsView.vue'

export const router = createRouter({
  history: createWebHistory(),
  routes: [
    { path: '/', redirect: '/login' },
    { path: '/login', name: 'login', component: LoginView },
    { path: '/home', name: 'home', component: HomeView, meta: { requiresAuth: true } },
    { path: '/projetos', name: 'projects', component: ProjectsView, meta: { requiresAuth: true } },
    { path: '/projetos/:id/dashboard', name: 'project-dashboard', component: ProjectDashboardView, meta: { requiresAuth: true } },
    { path: '/projetos/:id/board', name: 'board', component: BoardView, meta: { requiresAuth: true } },
    { path: '/projetos/:id/cronograma', name: 'schedule', component: ScheduleView, meta: { requiresAuth: true } },
    { path: '/projetos/:id/recursos', name: 'resources', component: ResourcesView, meta: { requiresAuth: true } },
    { path: '/projetos/:id/custos', name: 'expenses', component: ProjectExpensesView, meta: { requiresAuth: true } },
    { path: '/projetos/:id/notificacoes', name: 'project-notifications', component: ProjectNotificationsView, meta: { requiresAuth: true } },
    { path: '/projetos/:id/configuracoes', name: 'project-settings', component: ProjectSettingsView, meta: { requiresAuth: true } },
    { path: '/projetos/:id/acompanhamento/atualizacoes', name: 'project-updates', component: ProjectUpdatesView, meta: { requiresAuth: true } },
    { path: '/ia', name: 'ia', component: IaView, meta: { requiresAuth: true } },
    { path: '/configuracoes', name: 'settings', component: SettingsView, meta: { requiresAuth: true } },
    { path: '/customers', name: 'customers', component: CustomersView, meta: { requiresAuth: true } },
  ],
})

router.beforeEach((to) => {
  if (to.meta.requiresAuth && !container.session.load()) return { name: 'login' }
})
