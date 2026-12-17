// The API sends most enums as numbers; these map them to labels (order must match the C# enums)

const opts = (labels) => labels.map((label, value) => ({ value, label }))

export const RoomCategory = ['Bedroom', 'Meeting room', 'Hall', 'Office', 'Restaurant']
export const Ventilation = ['Non-AC', 'AC']
export const VentilationOptions = opts(Ventilation)

export const BookingStatus = ['Confirmed', 'Checked in', 'Checked out', 'Cancelled']
export const BookingStatusOptions = opts(BookingStatus)
export const BookingStatusTone = ['blue', 'green', 'gray', 'red']

export const PaymentStatusTone = { Unpaid: 'red', PartiallyPaid: 'amber', Paid: 'green', RefundDue: 'purple' }

export const PaymentMethod = ['Cash', 'Card', 'UPI', 'Bank transfer', 'Online']
export const PaymentMethodOptions = opts(PaymentMethod)

export const DiscountType = ['None', 'Percent', 'Amount']

export const OrderType = { DineIn: 'Dine-in', RoomService: 'Room service', Takeaway: 'Takeaway' }
export const OrderTypeValue = { DineIn: 0, RoomService: 1, Takeaway: 2 }
export const KitchenStatus = ['Pending', 'Preparing', 'Ready', 'Served', 'Cancelled']
export const KitchenTone = { Pending: 'gray', Preparing: 'amber', Ready: 'blue', Served: 'green', Cancelled: 'red' }

export const ItcUsage = ['Taxable supplies (full ITC)', 'No-ITC supplies (reverse)', 'Common (Rule 42)', 'Blocked 17(5)']
export const ItcUsageOptions = opts(ItcUsage)
export const PurchaseCategory = ['Inputs (goods)', 'Input services', 'Capital goods']
export const PurchaseCategoryOptions = opts(PurchaseCategory)

export const ROLE_ADMIN = 'Admin'
export const ROLE_CUSTOMER = 'Customer'   // hotel guest with an app login: sees the guest pages, not the staff ones
