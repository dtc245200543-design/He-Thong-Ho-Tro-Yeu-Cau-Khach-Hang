import {
  HubConnectionBuilder,
  HubConnectionState,
  LogLevel,
  type HubConnection,
} from "@microsoft/signalr";
import "./style.css";

type TicketStatus = "New" | "Assigned" | "InProgress" | "Resolved";

interface ClientSession {
  userId: string;
  accessToken: string;
  expiresAt: string;
}

interface TicketSummary {
  ticketId: string;
  content: string;
  priority: string;
  status: TicketStatus;
  assignedUserId: string | null;
  assignedGroupId: string | null;
  createdAt: string;
  updatedAt: string;
}

interface TicketHistoryItem {
  ticketHistoryId: string;
  changedByUserId: string | null;
  changeType: string;
  oldStatus: TicketStatus | null;
  newStatus: TicketStatus | null;
  oldAssignedUserId: string | null;
  newAssignedUserId: string | null;
  oldAssignedGroupId: string | null;
  newAssignedGroupId: string | null;
  changedAt: string;
}

interface TicketDetail extends TicketSummary {
  submittedByUserId: string;
  history: TicketHistoryItem[];
}

interface TicketChangedNotification {
  ticketId: string;
  status: TicketStatus;
}

interface ProblemDetails {
  title?: string;
  detail?: string;
}

const apiUrl = (import.meta.env.VITE_SUPPORT_API_URL || "/api").replace(/\/$/, "");
const signalRUrl =
  import.meta.env.VITE_SIGNALR_URL || "/notifications/hubs/ticket-notifications";
const sessionKey = "customerSupport.clientSession";
const statusNames: Record<TicketStatus, string> = {
  New: "Mới",
  Assigned: "Đã phân công",
  InProgress: "Đang xử lý",
  Resolved: "Đã giải quyết",
};

function element<T extends HTMLElement>(selector: string): T {
  const found = document.querySelector<T>(selector);
  if (!found) {
    throw new Error(`Không tìm thấy thành phần giao diện: ${selector}`);
  }

  return found;
}

const authView = element<HTMLElement>("#auth-view");
const workspaceView = element<HTMLElement>("#workspace-view");
const authForm = element<HTMLFormElement>("#auth-form");
const authError = element<HTMLElement>("#auth-error");
const authHeading = element<HTMLElement>("#auth-heading");
const authSubmit = element<HTMLButtonElement>("#auth-submit");
const passwordInput = element<HTMLInputElement>("#password");
const loginMode = element<HTMLButtonElement>("#login-mode");
const registerMode = element<HTMLButtonElement>("#register-mode");
const realtimeStatus = element<HTMLElement>("#realtime-status");
const ticketForm = element<HTMLFormElement>("#ticket-form");
const ticketFormMessage = element<HTMLElement>("#ticket-form-message");
const listMessage = element<HTMLElement>("#list-message");
const ticketList = element<HTMLElement>("#ticket-list");
const ticketDetail = element<HTMLElement>("#ticket-detail");

let session: ClientSession | null = readSession();
let isRegistering = false;
let connection: HubConnection | null = null;
let reconnectTimer: number | undefined;
let selectedTicketId: string | null = null;

function readSession(): ClientSession | null {
  const serialized = sessionStorage.getItem(sessionKey);
  if (!serialized) {
    return null;
  }

  try {
    const saved = JSON.parse(serialized) as ClientSession;
    if (
      !saved.userId ||
      !saved.accessToken ||
      Date.parse(saved.expiresAt) <= Date.now()
    ) {
      sessionStorage.removeItem(sessionKey);
      return null;
    }

    return saved;
  } catch {
    sessionStorage.removeItem(sessionKey);
    return null;
  }
}

function showMessage(target: HTMLElement, message: string, isError = false): void {
  target.textContent = message;
  target.classList.toggle("error", isError);
  target.classList.toggle("success", !isError);
  target.hidden = false;
}

function clearMessage(target: HTMLElement): void {
  target.textContent = "";
  target.hidden = true;
  target.classList.remove("error", "success");
}

async function apiRequest<T>(
  path: string,
  init: RequestInit = {},
): Promise<T> {
  const headers = new Headers(init.headers);
  headers.set("Accept", "application/json");
  if (init.body) {
    headers.set("Content-Type", "application/json");
  }
  if (session) {
    headers.set("Authorization", `Bearer ${session.accessToken}`);
  }

  let response: Response;
  try {
    response = await fetch(`${apiUrl}${path}`, { ...init, headers });
  } catch {
    throw new Error("Không thể kết nối đến API. Hãy kiểm tra dịch vụ và thử lại.");
  }

  if (!response.ok) {
    const body = await response.text();
    let message =
      response.status === 401
        ? "Email hoặc mật khẩu không chính xác."
        : response.status === 409
          ? "Email này đã được đăng ký. Hãy đăng nhập hoặc dùng email khác."
          : response.status >= 500
            ? `API hiện không khả dụng (HTTP ${response.status}). Hãy thử lại sau.`
            : body || `Yêu cầu thất bại (${response.status}).`;
    if (body) {
      try {
        const problem = JSON.parse(body) as ProblemDetails;
        message =
          problem.detail ||
          problem.title ||
          (response.status >= 500 ? message : body);
      } catch {
        if (response.status < 500) {
          message = body;
        }
      }
    }

    throw new Error(message);
  }

  return (await response.json()) as T;
}

function setAuthMode(registering: boolean): void {
  isRegistering = registering;
  loginMode.classList.toggle("active", !registering);
  registerMode.classList.toggle("active", registering);
  authHeading.textContent = registering ? "Tạo tài khoản khách hàng" : "Chào mừng bạn trở lại";
  authSubmit.textContent = registering ? "Tạo tài khoản" : "Đăng nhập";
  passwordInput.autocomplete = registering ? "new-password" : "current-password";
  passwordInput.minLength = registering ? 12 : 1;
  clearMessage(authError);
}

function renderSession(): void {
  authView.hidden = session !== null;
  workspaceView.hidden = session === null;
  if (session) {
    void refreshTickets();
    void connectRealtime();
  } else {
    realtimeStatus.textContent = "Chưa đăng nhập";
  }
}

function statusBadge(status: TicketStatus): HTMLElement {
  const badge = document.createElement("span");
  badge.className = `status-badge status-${status.toLowerCase()}`;
  badge.textContent = statusNames[status];
  return badge;
}

function formatDate(value: string): string {
  return new Intl.DateTimeFormat("vi-VN", {
    dateStyle: "medium",
    timeStyle: "short",
  }).format(new Date(value));
}

function renderTicketList(tickets: TicketSummary[]): void {
  ticketList.replaceChildren();
  if (tickets.length === 0) {
    const empty = document.createElement("p");
    empty.className = "empty-list";
    empty.textContent = "Bạn chưa có yêu cầu nào. Hãy tạo yêu cầu đầu tiên.";
    ticketList.append(empty);
    return;
  }

  for (const ticket of tickets) {
    const button = document.createElement("button");
    button.type = "button";
    button.className = "ticket-card";
    button.dataset.ticketId = ticket.ticketId;
    button.classList.toggle("selected", ticket.ticketId === selectedTicketId);

    const content = document.createElement("span");
    content.className = "ticket-card-content";
    content.textContent = ticket.content;
    const meta = document.createElement("span");
    meta.className = "ticket-card-meta";
    meta.textContent = `${ticket.priority} · ${formatDate(ticket.updatedAt)}`;
    const status = statusBadge(ticket.status);
    const text = document.createElement("span");
    text.className = "ticket-card-text";
    text.append(content, meta);
    button.append(text, status);
    button.addEventListener("click", () => void loadTicketDetail(ticket.ticketId));
    ticketList.append(button);
  }
}

async function refreshTickets(): Promise<void> {
  if (!session) {
    return;
  }

  clearMessage(listMessage);
  try {
    const tickets = await apiRequest<TicketSummary[]>(
      `/users/${encodeURIComponent(session.userId)}/tickets`,
    );
    renderTicketList(tickets);
    if (selectedTicketId && tickets.some((item) => item.ticketId === selectedTicketId)) {
      await loadTicketDetail(selectedTicketId);
    } else if (selectedTicketId) {
      selectedTicketId = null;
      renderEmptyDetail();
    }
  } catch (error) {
    showMessage(listMessage, errorMessage(error), true);
  }
}

function renderEmptyDetail(): void {
  const empty = document.createElement("div");
  empty.className = "empty-detail";
  const icon = document.createElement("span");
  icon.className = "empty-icon";
  icon.setAttribute("aria-hidden", "true");
  icon.textContent = "↗";
  const heading = document.createElement("h2");
  heading.textContent = "Chi tiết yêu cầu";
  const message = document.createElement("p");
  message.textContent = "Chọn một yêu cầu để xem thông tin và lịch sử cập nhật.";
  empty.append(icon, heading, message);
  ticketDetail.replaceChildren(empty);
}

function appendDetailRow(container: HTMLElement, label: string, value: string): void {
  const row = document.createElement("div");
  row.className = "detail-row";
  const title = document.createElement("span");
  title.className = "detail-label";
  title.textContent = label;
  const text = document.createElement("span");
  text.className = "detail-value";
  text.textContent = value;
  row.append(title, text);
  container.append(row);
}

function renderTicketDetail(ticket: TicketDetail): void {
  const header = document.createElement("div");
  header.className = "detail-header";
  const eyebrow = document.createElement("p");
  eyebrow.className = "eyebrow";
  eyebrow.textContent = "CHI TIẾT YÊU CẦU";
  const title = document.createElement("h2");
  title.textContent = "Yêu cầu hỗ trợ";
  const id = document.createElement("p");
  id.className = "ticket-id";
  id.textContent = ticket.ticketId;
  header.append(eyebrow, title, id, statusBadge(ticket.status));

  const description = document.createElement("p");
  description.className = "detail-description";
  description.textContent = ticket.content;

  const facts = document.createElement("div");
  facts.className = "detail-facts";
  appendDetailRow(facts, "Mức ưu tiên", ticket.priority);
  appendDetailRow(facts, "Ngày tạo", formatDate(ticket.createdAt));
  appendDetailRow(facts, "Cập nhật", formatDate(ticket.updatedAt));
  if (ticket.assignedGroupId) {
    appendDetailRow(facts, "Nhóm phụ trách", ticket.assignedGroupId);
  }
  if (ticket.assignedUserId) {
    appendDetailRow(facts, "Nhân viên phụ trách", ticket.assignedUserId);
  }
  if (!ticket.assignedGroupId && !ticket.assignedUserId) {
    appendDetailRow(facts, "Phân công", "Đang chờ phân công");
  }

  const historyHeading = document.createElement("h3");
  historyHeading.className = "history-heading";
  historyHeading.textContent = "Lịch sử cập nhật";
  const history = document.createElement("ol");
  history.className = "history-list";
  for (const item of ticket.history) {
    const entry = document.createElement("li");
    const change = document.createElement("strong");
    change.textContent = item.newStatus
      ? statusNames[item.newStatus]
      : item.changeType;
    const date = document.createElement("time");
    date.dateTime = item.changedAt;
    date.textContent = formatDate(item.changedAt);
    entry.append(change, date);
    history.append(entry);
  }
  if (ticket.history.length === 0) {
    const entry = document.createElement("li");
    entry.textContent = "Chưa có cập nhật.";
    history.append(entry);
  }

  ticketDetail.replaceChildren(header, description, facts, historyHeading, history);
}

async function loadTicketDetail(ticketId: string): Promise<void> {
  selectedTicketId = ticketId;
  try {
    const ticket = await apiRequest<TicketDetail>(`/tickets/${encodeURIComponent(ticketId)}`);
    renderTicketDetail(ticket);
    ticketList.querySelectorAll(".ticket-card").forEach((card) => {
      card.classList.toggle("selected", card instanceof HTMLElement
        && card.dataset.ticketId === ticket.ticketId);
    });
  } catch (error) {
    showMessage(listMessage, errorMessage(error), true);
  }
}

function errorMessage(error: unknown): string {
  return error instanceof Error ? error.message : "Đã xảy ra lỗi không xác định.";
}

function setRealtimeMessage(message: string, connected: boolean): void {
  realtimeStatus.textContent = message;
  realtimeStatus.classList.toggle("is-connected", connected);
  realtimeStatus.classList.toggle("is-disconnected", !connected);
}

function scheduleReconnect(): void {
  if (!session || !connection || reconnectTimer !== undefined) {
    return;
  }

  reconnectTimer = window.setTimeout(() => {
    reconnectTimer = undefined;
    void connectRealtime();
  }, 5000);
}

async function connectRealtime(): Promise<void> {
  if (!session) {
    return;
  }
  if (!connection) {
    connection = new HubConnectionBuilder()
      .withUrl(signalRUrl, {
        accessTokenFactory: () => session?.accessToken ?? "",
      })
      .withAutomaticReconnect()
      .configureLogging(LogLevel.Error)
      .build();
    connection.on("TicketChanged", async (notification: TicketChangedNotification) => {
      showMessage(
        listMessage,
        `Yêu cầu ${notification.ticketId} vừa chuyển sang trạng thái ${statusNames[notification.status]}.`,
      );
      await refreshTickets();
      if (selectedTicketId === notification.ticketId) {
        await loadTicketDetail(notification.ticketId);
      }
    });
    connection.onreconnecting(() => {
      setRealtimeMessage("Đang kết nối lại SignalR…", false);
    });
    connection.onreconnected(() => {
      setRealtimeMessage("Đang nhận cập nhật trực tiếp", true);
      void refreshTickets();
    });
    connection.onclose(() => {
      setRealtimeMessage("Mất kết nối SignalR — sẽ thử kết nối lại.", false);
      scheduleReconnect();
    });
  }

  if (connection.state !== HubConnectionState.Disconnected) {
    return;
  }

  setRealtimeMessage("Đang kết nối SignalR…", false);
  try {
    await connection.start();
    setRealtimeMessage("Đang nhận cập nhật trực tiếp", true);
  } catch {
    setRealtimeMessage("Không kết nối được SignalR — sẽ thử lại sau.", false);
    scheduleReconnect();
  }
}

async function stopRealtime(): Promise<void> {
  if (reconnectTimer !== undefined) {
    window.clearTimeout(reconnectTimer);
    reconnectTimer = undefined;
  }

  const previousConnection = connection;
  connection = null;
  if (previousConnection) {
    await previousConnection.stop();
  }
}

authForm.addEventListener("submit", async (event) => {
  event.preventDefault();
  clearMessage(authError);
  authSubmit.disabled = true;
  const form = new FormData(authForm);
  const credentials = {
    email: String(form.get("email") ?? ""),
    password: String(form.get("password") ?? ""),
  };
  try {
    session = await apiRequest<ClientSession>(
      isRegistering ? "/auth/register" : "/auth/login",
      { method: "POST", body: JSON.stringify(credentials) },
    );
    sessionStorage.setItem(sessionKey, JSON.stringify(session));
    renderSession();
  } catch (error) {
    showMessage(authError, errorMessage(error), true);
  } finally {
    authSubmit.disabled = false;
  }
});

loginMode.addEventListener("click", () => setAuthMode(false));
registerMode.addEventListener("click", () => setAuthMode(true));
element<HTMLButtonElement>("#refresh-tickets").addEventListener("click", () => {
  void refreshTickets();
});
element<HTMLButtonElement>("#logout").addEventListener("click", () => {
  session = null;
  sessionStorage.removeItem(sessionKey);
  selectedTicketId = null;
  ticketList.replaceChildren();
  renderEmptyDetail();
  void stopRealtime();
  renderSession();
});
ticketForm.addEventListener("submit", async (event) => {
  event.preventDefault();
  if (!session) {
    return;
  }

  clearMessage(ticketFormMessage);
  const submit = ticketForm.querySelector<HTMLButtonElement>('button[type="submit"]');
  if (submit) {
    submit.disabled = true;
  }
  const form = new FormData(ticketForm);
  try {
    const ticket = await apiRequest<TicketDetail>("/tickets", {
      method: "POST",
      body: JSON.stringify({
        submittedByUserId: session.userId,
        content: String(form.get("content") ?? ""),
        priority: String(form.get("priority") ?? "Normal"),
      }),
    });
    ticketForm.reset();
    selectedTicketId = ticket.ticketId;
    showMessage(ticketFormMessage, "Yêu cầu đã được gửi thành công.");
    await refreshTickets();
    await loadTicketDetail(ticket.ticketId);
  } catch (error) {
    showMessage(ticketFormMessage, errorMessage(error), true);
  } finally {
    if (submit) {
      submit.disabled = false;
    }
  }
});

setAuthMode(false);
renderEmptyDetail();
renderSession();
