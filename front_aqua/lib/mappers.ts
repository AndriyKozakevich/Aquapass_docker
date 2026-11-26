import { Order, Ticket } from "@/types/orders";
import { StaffMember } from "@/types/staff";

export const mapBackendStaffToFrontend = (raw: any): StaffMember => {
  const rawRole = raw.role || raw.Role || "Cashier";

  return {
    id: raw.id || raw.Id || "",
    fullName: raw.fullName || raw.FullName || "Невідомий",
    email: raw.email || raw.Email || "",
    role: rawRole === "Admin" ? "Admin" : "Cashier",
    createdAt: (raw.createdAt || raw.CreatedAt)
      ? new Date(raw.createdAt || raw.CreatedAt)
      : new Date(),
  };
};

const formatTicketName = (rawName: string = ""): string => {
  const lower = rawName.toLowerCase();
  if (lower.includes("дит") || lower.includes("child")) return "Дитячий квиток";
  if (lower.includes("дор") || lower.includes("adult")) return "Дорослий квиток";
  if (lower.includes("бунгало") || lower.includes("bungalow")) return "Бунгало";
  if (lower.includes("лежак") || lower.includes("sunbed")) return "Шезлонг";
  return rawName.replace(/\s*\(.*?\)\s*/g, "").trim() || "Вхідний квиток";
};

export const mapBackendOrderToFrontend = (raw: any): Order => {
  const rawTickets: any[] = raw.tickets || raw.Tickets || [];
  const rawStatus = String(raw.status ?? raw.Status ?? "created").trim().toLowerCase();

  let presentationType: "pending" | "paid" | "validated" | "cancelled" = "pending";
  let presentationLabel = "Очікує оплати";

  const hasValidated = rawTickets.some(
    (t: any) => String(t.status ?? t.Status ?? "").trim().toLowerCase() === "used"
  );

  if (rawStatus === "cancelled" || rawStatus === "canceled" || rawStatus === "3") {
    presentationType = "cancelled";
    presentationLabel = "Скасовано";
  } else if (hasValidated || rawStatus === "completed") {
    presentationType = "validated";
    presentationLabel = "Валідовано";
  } else if (rawStatus === "paid" || rawStatus === "confirmed" || rawStatus === "2") {
    presentationType = "paid";
    presentationLabel = "Оплачено";
  } else {
    // created (0), pending (1) або будь-який інший неоплачений статус
    presentationType = "pending";
    presentationLabel = "Очікує оплати";
  }

  const fName = raw.customerFirstName || raw.CustomerFirstName || raw.firstName || raw.FirstName || "";
  const lName = raw.customerLastName || raw.CustomerLastName || raw.lastName || raw.LastName || "";
  const fullName =
    [lName, fName].filter(Boolean).join(" ") ||
    raw.customerName ||
    raw.CustomerName ||
    "Гість без імені";

  const mappedTickets: Ticket[] = rawTickets.map((t: any) => {
    const rawName = t.tariffName || t.TariffName || t.entranceType || t.EntranceType || "";
    return {
      id: t.id || t.Id || t.ticketId || t.TicketId || Math.random().toString(),
      ticketCode: t.ticketCode || t.TicketCode || "",
      displayName: formatTicketName(rawName),
      tariffName: formatTicketName(rawName),
      price: t.price ?? t.Price ?? t.totalPrice ?? t.TotalPrice ?? t.entrancePrice ?? t.EntrancePrice ?? 0,
      status: t.status || t.Status || "Created",
      sunbedInfo: t.sunbedInfo || t.SunbedInfo || t.sunbedDetails || t.SunbedDetails || null,
      isChild: rawName.toLowerCase().includes("дит") || rawName.toLowerCase().includes("child"),
      isBungalow: rawName.toLowerCase().includes("бунгало") || rawName.toLowerCase().includes("bungalow"),
    };
  });

  return {
    id: raw.id || raw.Id || raw.orderId || raw.OrderId,
    orderNumber: raw.orderNumber || raw.OrderNumber || raw.id || raw.Id || "N/A",
    visitDate: (raw.visitDate || raw.VisitDate) ? new Date(raw.visitDate || raw.VisitDate) : null,
    createdAt: (raw.createdAt || raw.CreatedAt) ? new Date(raw.createdAt || raw.CreatedAt) : null,
    customerFullName: fullName,
    customerEmail: raw.customerEmail || raw.CustomerEmail || "Не вказано",
    customerPhone: raw.customerPhone || raw.CustomerPhone || "—",
    totalAmount: raw.totalAmount ?? raw.TotalAmount ?? 0,
    tickets: mappedTickets,
    presentation: {
      label: presentationLabel,
      type: presentationType,
    },
  };
};