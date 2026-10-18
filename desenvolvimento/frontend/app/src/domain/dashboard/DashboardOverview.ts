export interface DashboardOverview {
  customers: { active: number; total: number }
  flows: { published: number; active: number }
  microservices: { active: number }
  integrations: { active: number }
  uis: { published: number }
  parameters: { active: number }
}

export const emptyOverview = (): DashboardOverview => ({
  customers: { active: 0, total: 0 },
  flows: { published: 0, active: 0 },
  microservices: { active: 0 },
  integrations: { active: 0 },
  uis: { published: 0 },
  parameters: { active: 0 },
})
