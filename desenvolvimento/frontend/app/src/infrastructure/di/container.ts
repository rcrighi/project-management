import { GetDashboardOverview } from '@/application/dashboard/GetDashboardOverview'
import { GetPortfolioOverview } from '@/application/dashboard/GetPortfolioOverview'
import { ListDeadlineAlerts } from '@/application/alerts/AlertUseCases'
import { CreateProjectFromTemplate, DeleteTemplate, ListTemplates, SaveProjectAsTemplate } from '@/application/templates/TemplateUseCases'
import { HttpTemplateRepository } from '../templates/HttpTemplateRepository'
import { GetProjectInsights } from '@/application/insights/GetProjectInsights'
import {
  AddScheduleTask,
  ClearScheduleBaseline,
  SaveScheduleBaseline,
  AddImpactReason,
  AddTaskImpact,
  ConfigureBoard,
  DeleteImpactReason,
  UpdateImpactReason,
  DeleteTaskImpact,
  ListImpactReasons,
  UpdateTaskImpact,
  DeleteScheduleTask,
  GetSchedule,
  IndentScheduleTask,
  MoveScheduleTask,
  DuplicateScheduleTask,
  OutdentScheduleTask,
  SetScheduleTaskColumn,
  UpdateScheduleTask,
} from '@/application/schedules/ScheduleUseCases'
import {
  CreateProjectGroup,
  DeleteProject,
  DeleteProjectGroup,
  ListProjectGroups,
  ListProjects,
  MoveProject,
  DuplicateProject,
  SaveProject,
} from '@/application/projects/ProjectUseCases'
import {
  DeleteSsoProvider,
  GetPublicSettings,
  GetSettings,
  SaveSsoProvider,
  UpdateGeneralSettings,
  UpdateLoginSettings,
  UpdateSecuritySettings,
} from '@/application/settings/SettingsUseCases'
import { AddChecklistItem, DeleteChecklistItem, ListTaskChecklist, UpdateChecklistItem } from '@/application/checklists/ChecklistUseCases'
import { AddTaskAttachment, DeleteTaskAttachment, DownloadTaskAttachment, ListTaskAttachments, UpdateTaskAttachment } from '@/application/attachments/AttachmentUseCases'
import { AddTaskComment, DeleteTaskComment, ListTaskComments, UpdateTaskComment } from '@/application/comments/CommentUseCases'
import { ListMentionableUsers, ListMyNotifications, MarkAllNotificationsRead, MarkNotificationRead } from '@/application/mentions/MentionUseCases'
import { GetTaskHistory } from '@/application/audit/GetTaskHistory'
import { GetProjectUpdates } from '@/application/audit/GetProjectUpdates'
import { GetProjectNotificationSettings, GetTaskUpdates, SaveProjectNotificationSettings, SendTaskUpdateReminder } from '@/application/projectNotifications/ProjectNotificationSettingsUseCases'
import { GetRepositoryVulnerabilities } from '@/application/sourceControl/VulnerabilityUseCases'
import { GetRepositoryActivity } from '@/application/sourceControl/RepositoryActivityUseCases'
import { DeleteScmConnection, ListScmConnections, SaveScmConnection, TestScmConnection } from '@/application/sourceControl/ScmConnectionUseCases'
import { AiCliLogin, DeleteAiAccount, GetAiCliStatus, ListAiAccounts, ListAiModels, SaveAiAccount, TestAiAccount } from '@/application/ai/AiAccountUseCases'
import { ApplyScheduleAdjustment, ApplySchedulePlan, RunAssistant } from '@/application/assistant/AssistantUseCases'
import { DeleteResource, GetProjectCost, ListResources, SaveResource } from '@/application/resources/ResourceUseCases'
import { DeleteCalendar, DeleteCalendarEvent, ListCalendars, SaveBaseCalendar, SaveCalendarEvent, SetResourceCalendar } from '@/application/calendars/CalendarUseCases'
import { HttpCalendarRepository } from '../calendars/HttpCalendarRepository'
import { DeleteExpense, ListExpenses, SaveExpense } from '@/application/expenses/ExpenseUseCases'
import { GetNotificationSettings, SaveNotificationSettings, SendTestEmail } from '@/application/notifications/NotificationUseCases'
import { DeleteNotificationGroup, ListNotificationGroups, ListNotificationLog, SaveNotificationGroup, TestNotificationGroup } from '@/application/projectNotifications/ProjectNotificationUseCases'
import { Login } from '@/application/auth/LoginUseCase'
import {
  CreateCustomer,
  DeleteCustomer,
  ListCustomers,
  UpdateCustomer,
} from '@/application/customers/CustomerUseCases'
import { BrowserSessionStorage } from '../auth/BrowserSessionStorage'
import { HttpAuthRepository } from '../auth/HttpAuthRepository'
import { HttpAlertRepository } from '../alerts/HttpAlertRepository'
import { HttpAssistantRepository } from '../assistant/HttpAssistantRepository'
import { HttpAiAccountRepository } from '../ai/HttpAiAccountRepository'
import { HttpProjectNotificationSettingsRepository } from '../projectNotifications/HttpProjectNotificationSettingsRepository'
import { HttpVulnerabilityRepository } from '../sourceControl/HttpVulnerabilityRepository'
import { HttpRepositoryActivityRepository } from '../sourceControl/HttpRepositoryActivityRepository'
import { HttpScmConnectionRepository } from '../sourceControl/HttpScmConnectionRepository'
import { HttpAuditRepository } from '../audit/HttpAuditRepository'
import { HttpCommentRepository } from '../comments/HttpCommentRepository'
import { HttpChecklistRepository } from '../checklists/HttpChecklistRepository'
import { HttpAttachmentRepository } from '../attachments/HttpAttachmentRepository'
import { HttpDashboardRepository } from '../dashboard/HttpDashboardRepository'
import { HttpCustomerRepository } from '../customers/HttpCustomerRepository'
import { HttpExpenseRepository } from '../expenses/HttpExpenseRepository'
import { HttpMentionRepository } from '../mentions/HttpMentionRepository'
import { HttpNotificationRepository } from '../notifications/HttpNotificationRepository'
import { HttpProjectNotificationRepository } from '../projectNotifications/HttpProjectNotificationRepository'
import { HttpResourceRepository } from '../resources/HttpResourceRepository'
import { HttpProjectRepository } from '../projects/HttpProjectRepository'
import { HttpProgressRepository } from '../insights/HttpProgressRepository'
import { HttpScheduleRepository } from '../schedules/HttpScheduleRepository'
import { HttpSettingsRepository } from '../settings/HttpSettingsRepository'
import { EndpointSettings } from '../http/EndpointSettings'
import { FetchHttpClient } from '../http/HttpClient'

/** Composition root: único lugar que conhece as implementações concretas. */
const endpointSettings = new EndpointSettings()
const sessionStorage = new BrowserSessionStorage()
const http = new FetchHttpClient(
  () => endpointSettings.get(),
  (...args) => fetch(...args),
  () => sessionStorage.load()?.token ?? null,
  () => {
    sessionStorage.clear()
    window.location.assign('/login')
  },
)
const repository = new HttpCustomerRepository(http)
const settingsRepository = new HttpSettingsRepository(http)
const projectRepository = new HttpProjectRepository(http)
const scheduleRepository = new HttpScheduleRepository(http)
const templateRepository = new HttpTemplateRepository(http)
const progressRepository = new HttpProgressRepository(http)
const commentRepository = new HttpCommentRepository(http)
const attachmentRepository = new HttpAttachmentRepository(http)
const checklistRepository = new HttpChecklistRepository(http)
const mentionRepository = new HttpMentionRepository(http)
const aiAccountRepository = new HttpAiAccountRepository(http)
const scmConnectionRepository = new HttpScmConnectionRepository(http)
const projectNotificationSettingsRepository = new HttpProjectNotificationSettingsRepository(http)
const resourceRepository = new HttpResourceRepository(http)
const calendarRepository = new HttpCalendarRepository(http)
const expenseRepository = new HttpExpenseRepository(http)
const notificationRepository = new HttpNotificationRepository(http)
const projectNotificationRepository = new HttpProjectNotificationRepository(http)
const assistantRepository = new HttpAssistantRepository(http)

const listProjects = new ListProjects(projectRepository)
const auditRepository = new HttpAuditRepository(http)
const getProjectInsights = new GetProjectInsights(scheduleRepository, progressRepository)

export const container = {
  login: new Login(new HttpAuthRepository(http), sessionStorage),
  session: sessionStorage,
  endpointSettings,
  getDashboardOverview: new GetDashboardOverview(new HttpDashboardRepository(repository)),
  getSettings: new GetSettings(settingsRepository),
  getPublicSettings: new GetPublicSettings(settingsRepository),
  updateGeneralSettings: new UpdateGeneralSettings(settingsRepository),
  updateLoginSettings: new UpdateLoginSettings(settingsRepository),
  updateSecuritySettings: new UpdateSecuritySettings(settingsRepository),
  saveSsoProvider: new SaveSsoProvider(settingsRepository),
  deleteSsoProvider: new DeleteSsoProvider(settingsRepository),
  listProjects,
  saveProject: new SaveProject(projectRepository),
  deleteProject: new DeleteProject(projectRepository),
  moveProject: new MoveProject(projectRepository),
  duplicateProject: new DuplicateProject(projectRepository),
  listProjectGroups: new ListProjectGroups(projectRepository),
  listTemplates: new ListTemplates(templateRepository),
  saveProjectAsTemplate: new SaveProjectAsTemplate(templateRepository),
  deleteTemplate: new DeleteTemplate(templateRepository),
  createProjectFromTemplate: new CreateProjectFromTemplate(templateRepository),
  createProjectGroup: new CreateProjectGroup(projectRepository),
  deleteProjectGroup: new DeleteProjectGroup(projectRepository),
  getSchedule: new GetSchedule(scheduleRepository),
  addScheduleTask: new AddScheduleTask(scheduleRepository),
  updateScheduleTask: new UpdateScheduleTask(scheduleRepository),
  deleteScheduleTask: new DeleteScheduleTask(scheduleRepository),
  indentScheduleTask: new IndentScheduleTask(scheduleRepository),
  outdentScheduleTask: new OutdentScheduleTask(scheduleRepository),
  moveScheduleTask: new MoveScheduleTask(scheduleRepository),
  duplicateScheduleTask: new DuplicateScheduleTask(scheduleRepository),
  setScheduleTaskColumn: new SetScheduleTaskColumn(scheduleRepository),
  configureBoard: new ConfigureBoard(scheduleRepository),
  saveScheduleBaseline: new SaveScheduleBaseline(scheduleRepository),
  clearScheduleBaseline: new ClearScheduleBaseline(scheduleRepository),
  addTaskImpact: new AddTaskImpact(scheduleRepository),
  updateTaskImpact: new UpdateTaskImpact(scheduleRepository),
  deleteTaskImpact: new DeleteTaskImpact(scheduleRepository),
  listImpactReasons: new ListImpactReasons(scheduleRepository),
  addImpactReason: new AddImpactReason(scheduleRepository),
  updateImpactReason: new UpdateImpactReason(scheduleRepository),
  deleteImpactReason: new DeleteImpactReason(scheduleRepository),
  getProjectInsights,
  getPortfolioOverview: new GetPortfolioOverview(listProjects, getProjectInsights),
  listAiAccounts: new ListAiAccounts(aiAccountRepository),
  saveAiAccount: new SaveAiAccount(aiAccountRepository),
  deleteAiAccount: new DeleteAiAccount(aiAccountRepository),
  testAiAccount: new TestAiAccount(aiAccountRepository),
  getAiCliStatus: new GetAiCliStatus(aiAccountRepository),
  aiCliLogin: new AiCliLogin(aiAccountRepository),
  getProjectNotificationSettings: new GetProjectNotificationSettings(projectNotificationSettingsRepository),
  saveProjectNotificationSettings: new SaveProjectNotificationSettings(projectNotificationSettingsRepository),
  getTaskUpdates: new GetTaskUpdates(projectNotificationSettingsRepository),
  sendTaskUpdateReminder: new SendTaskUpdateReminder(projectNotificationSettingsRepository),
  getRepositoryVulnerabilities: new GetRepositoryVulnerabilities(new HttpVulnerabilityRepository(http)),
  getRepositoryActivity: new GetRepositoryActivity(new HttpRepositoryActivityRepository(http)),
  listScmConnections: new ListScmConnections(scmConnectionRepository),
  saveScmConnection: new SaveScmConnection(scmConnectionRepository),
  deleteScmConnection: new DeleteScmConnection(scmConnectionRepository),
  testScmConnection: new TestScmConnection(scmConnectionRepository),
  runAssistant: new RunAssistant(assistantRepository),
  applySchedulePlan: new ApplySchedulePlan(assistantRepository),
  applyScheduleAdjustment: new ApplyScheduleAdjustment(assistantRepository),
  listAiModels: new ListAiModels(aiAccountRepository),
  getTaskHistory: new GetTaskHistory(auditRepository),
  getProjectUpdates: new GetProjectUpdates(scheduleRepository, progressRepository, auditRepository),
  listTaskComments: new ListTaskComments(commentRepository),
  addTaskComment: new AddTaskComment(commentRepository),
  updateTaskComment: new UpdateTaskComment(commentRepository),
  deleteTaskComment: new DeleteTaskComment(commentRepository),
  listTaskChecklist: new ListTaskChecklist(checklistRepository),
  addChecklistItem: new AddChecklistItem(checklistRepository),
  updateChecklistItem: new UpdateChecklistItem(checklistRepository),
  deleteChecklistItem: new DeleteChecklistItem(checklistRepository),
  listTaskAttachments: new ListTaskAttachments(attachmentRepository),
  addTaskAttachment: new AddTaskAttachment(attachmentRepository),
  updateTaskAttachment: new UpdateTaskAttachment(attachmentRepository),
  deleteTaskAttachment: new DeleteTaskAttachment(attachmentRepository),
  downloadTaskAttachment: new DownloadTaskAttachment(attachmentRepository),
  listDeadlineAlerts: new ListDeadlineAlerts(new HttpAlertRepository(http)),
  listMentionableUsers: new ListMentionableUsers(mentionRepository),
  listMyNotifications: new ListMyNotifications(mentionRepository),
  markNotificationRead: new MarkNotificationRead(mentionRepository),
  markAllNotificationsRead: new MarkAllNotificationsRead(mentionRepository),
  getNotificationSettings: new GetNotificationSettings(notificationRepository),
  saveNotificationSettings: new SaveNotificationSettings(notificationRepository),
  sendTestEmail: new SendTestEmail(notificationRepository),
  listNotificationGroups: new ListNotificationGroups(projectNotificationRepository),
  saveNotificationGroup: new SaveNotificationGroup(projectNotificationRepository),
  deleteNotificationGroup: new DeleteNotificationGroup(projectNotificationRepository),
  testNotificationGroup: new TestNotificationGroup(projectNotificationRepository),
  listNotificationLog: new ListNotificationLog(projectNotificationRepository),
  listExpenses: new ListExpenses(expenseRepository),
  saveExpense: new SaveExpense(expenseRepository),
  deleteExpense: new DeleteExpense(expenseRepository),
  listResources: new ListResources(resourceRepository),
  saveResource: new SaveResource(resourceRepository),
  deleteResource: new DeleteResource(resourceRepository),
  getProjectCost: new GetProjectCost(resourceRepository),
  listCalendars: new ListCalendars(calendarRepository),
  saveBaseCalendar: new SaveBaseCalendar(calendarRepository),
  deleteCalendar: new DeleteCalendar(calendarRepository),
  setResourceCalendar: new SetResourceCalendar(calendarRepository),
  saveCalendarEvent: new SaveCalendarEvent(calendarRepository),
  deleteCalendarEvent: new DeleteCalendarEvent(calendarRepository),
  listCustomers: new ListCustomers(repository),
  createCustomer: new CreateCustomer(repository),
  updateCustomer: new UpdateCustomer(repository),
  deleteCustomer: new DeleteCustomer(repository),
}

export type Container = typeof container
