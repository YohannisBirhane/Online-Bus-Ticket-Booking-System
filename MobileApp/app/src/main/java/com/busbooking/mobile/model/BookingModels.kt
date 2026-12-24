package com.busbooking.mobile.model

import com.google.gson.annotations.SerializedName

data class ProfileResponse(
    @SerializedName("fullName")
    val fullName: String,
    @SerializedName("email")
    val email: String,
    @SerializedName("phoneNumber")
    val phoneNumber: String,
    @SerializedName("role")
    val role: String
)

data class ProfileUpdateRequest(
    @SerializedName("fullName")
    val fullName: String,
    @SerializedName("phoneNumber")
    val phoneNumber: String,
    @SerializedName("email")
    val email: String
)

data class ChangePasswordRequest(
    @SerializedName("oldPassword")
    val oldPassword: String,
    @SerializedName("newPassword")
    val newPassword: String
)

data class DriverAssignment(
    @SerializedName("busId")
    val busId: Long,
    @SerializedName("busName")
    val busName: String,
    @SerializedName("busModel")
    val busModel: String,
    @SerializedName("busLevel")
    val busLevel: String,
    @SerializedName("seatCapacity")
    val seatCapacity: Int,
    @SerializedName("plateNumber")
    val plateNumber: String,
    @SerializedName("routeId")
    val routeId: Long,
    @SerializedName("origin")
    val origin: String,
    @SerializedName("destination")
    val destination: String,
    @SerializedName("pricePerSeat")
    val pricePerSeat: Double,
    @SerializedName("driverName")
    val driverName: String,
    @SerializedName("driverPhone")
    val driverPhone: String
)

data class PassengerManifestEntry(
    @SerializedName(value = "passengerName", alternate = ["fullName"])
    val passengerName: String,
    @SerializedName("phoneNumber")
    val phoneNumber: String,
    @SerializedName("seatNumber")
    val seatNumber: String,
    @SerializedName("ticketNumber")
    val ticketNumber: String,
    @SerializedName("isBoarded")
    val isBoarded: Boolean = false,
    @SerializedName("totalTicketsForPassenger")
    val totalTicketsForPassenger: Int = 1
) {
    val fullName: String get() = passengerName
}

data class DriverTrip(
    @SerializedName("tripId")
    val tripId: String,
    @SerializedName("origin")
    val origin: String,
    @SerializedName("destination")
    val destination: String,
    @SerializedName("busName")
    val busName: String,
    @SerializedName("busLevel")
    val busLevel: String,
    @SerializedName("seatCapacity")
    val seatCapacity: Int,
    @SerializedName("departureTime")
    val departureTime: String,
    @SerializedName("expectedArrival")
    val expectedArrival: String,
    @SerializedName("fare")
    val fare: Double,
    @SerializedName("status")
    val status: String,
    @SerializedName("delayReason")
    val delayReason: String? = null,
    @SerializedName("seatsAvailable")
    val seatsAvailable: Int,
    @SerializedName("passengers")
    val passengers: List<PassengerManifestEntry>
)

data class LineupEntryResponse(
    @SerializedName("lineupId")
    val lineupId: Long,
    @SerializedName("routeId")
    val routeId: Long,
    @SerializedName("routeName")
    val routeName: String,
    @SerializedName("driverId")
    val driverId: String,
    @SerializedName("driverName")
    val driverName: String,
    @SerializedName("driverPhone")
    val driverPhone: String,
    @SerializedName("busName")
    val busName: String,
    @SerializedName("plateNumber")
    val plateNumber: String,
    @SerializedName("queuePosition")
    val queuePosition: Int,
    @SerializedName("status")
    val status: String,
    @SerializedName("hasActiveTrip")
    val hasActiveTrip: Boolean,
    @SerializedName("enteredAt")
    val enteredAt: String
)

data class DriverLineupStatus(
    @SerializedName("inLineup")
    val inLineup: Boolean,
    @SerializedName("isActive")
    val isActive: Boolean,
    @SerializedName("queuePosition")
    val queuePosition: Int,
    @SerializedName("driversAheadCount")
    val driversAheadCount: Int,
    @SerializedName("routeId")
    val routeId: Long?,
    @SerializedName("routeName")
    val routeName: String?,
    @SerializedName("routeQueue")
    val routeQueue: List<LineupEntryResponse>
)

data class DriverDashboard(
    @SerializedName("profile")
    val profile: ProfileResponse,
    @SerializedName("assignment")
    val assignment: DriverAssignment,
    @SerializedName("trips")
    val trips: List<DriverTrip>,
    @SerializedName("lineup")
    val lineup: DriverLineupStatus?
)

data class CreateTripRequest(
    @SerializedName("departureTime")
    val departureTime: String,
    @SerializedName("expectedArrival")
    val expectedArrival: String
)

data class PassengerTrip(
    @SerializedName("tripId")
    val tripId: String,
    @SerializedName("routeId")
    val routeId: Long = 0,
    @SerializedName("origin")
    val origin: String,
    @SerializedName("destination")
    val destination: String,
    @SerializedName("busName")
    val busName: String,
    @SerializedName("busLevel")
    val busLevel: String,
    @SerializedName("seatCapacity")
    val seatCapacity: Int,
    @SerializedName("departureTime")
    val departureTime: String,
    @SerializedName("expectedArrival")
    val expectedArrival: String,
    @SerializedName("fare")
    val fare: Double,
    @SerializedName("seatsAvailable")
    val seatsAvailable: Int,
    @SerializedName("occupiedSeats")
    val occupiedSeats: List<Int>,
    @SerializedName("driverName")
    val driverName: String,
    @SerializedName("driverPhone")
    val driverPhone: String,
    @SerializedName("status")
    val status: String = "Scheduled",
    @SerializedName("delayReason")
    val delayReason: String? = null
)

data class ReserveSeatRequest(
    @SerializedName("seatNumber")
    val seatNumber: Int
)

data class ReserveSeatsBatchRequest(
    @SerializedName("seatNumbers")
    val seatNumbers: List<Int>
)

data class ReservationResponse(
    @SerializedName("reservationId")
    val reservationId: String,
    @SerializedName("tripId")
    val tripId: String,
    @SerializedName("seatNumber")
    val seatNumber: Int,
    @SerializedName("totalAmount")
    val totalAmount: Double,
    @SerializedName("status")
    val status: String,
    @SerializedName("reservedUntil")
    val reservedUntil: String?,
    @SerializedName("ticketNumber")
    val ticketNumber: String?,
    @SerializedName("plateNumber")
    val plateNumber: String?
)

data class BatchReservationResponse(
    @SerializedName("tripId")
    val tripId: String,
    @SerializedName("reservations")
    val reservations: List<ReservationResponse>,
    @SerializedName("totalAmount")
    val totalAmount: Double,
    @SerializedName("status")
    val status: String,
    @SerializedName("reservedUntil")
    val reservedUntil: String?,
    @SerializedName("plateNumber")
    val plateNumber: String?
)

data class SimulatePaymentRequest(
    @SerializedName("succeeded")
    val succeeded: Boolean
)

data class VerifyTicketRequest(
    @SerializedName("ticketNumber")
    val ticketNumber: String,
    @SerializedName("tripId")
    val tripId: String? = null
)

data class TicketVerificationResponse(
    @SerializedName("valid")
    val valid: Boolean,
    @SerializedName("status")
    val status: String,
    @SerializedName("message")
    val message: String,
    @SerializedName("ticketNumber")
    val ticketNumber: String,
    @SerializedName("passengerName")
    val passengerName: String? = null,
    @SerializedName("seatNumber")
    val seatNumber: Int? = null,
    @SerializedName("tripId")
    val tripId: String? = null,
    @SerializedName("alreadyBoarded")
    val alreadyBoarded: Boolean = false
)

data class UpdateTripStatusRequest(
    @SerializedName("status")
    val status: String,
    @SerializedName("delayReason")
    val delayReason: String? = null
)

data class BatchSimulatePaymentRequest(
    @SerializedName("reservationIds")
    val reservationIds: List<String>,
    @SerializedName("succeeded")
    val succeeded: Boolean
)

data class PaymentMethodOptionResponse(
    @SerializedName("code")
    val code: String,
    @SerializedName("label")
    val label: String,
    @SerializedName("description")
    val description: String
)

data class InitializeChapaPaymentRequest(
    @SerializedName("reservationIds")
    val reservationIds: List<String>,
    @SerializedName("paymentMethod")
    val paymentMethod: String? = null
)

data class InitializeChapaPaymentResponse(
    @SerializedName("txRef")
    val txRef: String,
    @SerializedName("checkoutUrl")
    val checkoutUrl: String,
    @SerializedName("returnUrlPrefix")
    val returnUrlPrefix: String,
    @SerializedName("totalAmount")
    val totalAmount: Double,
    @SerializedName("expiresAt")
    val expiresAt: String
)

data class VerifyChapaPaymentRequest(
    @SerializedName("txRef")
    val txRef: String
)

data class PassengerTicketResponse(
    @SerializedName("ticketId")
    val ticketId: String,
    @SerializedName("ticketNumber")
    val ticketNumber: String,
    @SerializedName("tripId")
    val tripId: String,
    @SerializedName("origin")
    val origin: String,
    @SerializedName("destination")
    val destination: String,
    @SerializedName("busName")
    val busName: String,
    @SerializedName("busLevel")
    val busLevel: String,
    @SerializedName("plateNumber")
    val plateNumber: String,
    @SerializedName("seatNumber")
    val seatNumber: String,
    @SerializedName("seatsBought")
    val seatsBought: Int,
    @SerializedName("totalAmount")
    val totalAmount: Double,
    @SerializedName("issuedAt")
    val issuedAt: String,
    @SerializedName("departureTime")
    val departureTime: String,
    @SerializedName("ticketStatus")
    val ticketStatus: String,
    @SerializedName("refundFeePercent")
    val refundFeePercent: Double = 0.0,
    @SerializedName("allowRefunds")
    val allowRefunds: Boolean = true
)

data class RouteOptionResponse(
    @SerializedName("routeId")
    val routeId: Long,
    @SerializedName("routeName")
    val routeName: String,
    @SerializedName("origin")
    val origin: String,
    @SerializedName("destination")
    val destination: String
)

data class StationDriverOptionResponse(
    @SerializedName("driverId")
    val driverId: String,
    @SerializedName("userId")
    val userId: String,
    @SerializedName("fullName")
    val fullName: String,
    @SerializedName("phoneNumber")
    val phoneNumber: String,
    @SerializedName("busName")
    val busName: String,
    @SerializedName("plateNumber")
    val plateNumber: String,
    @SerializedName("currentRouteId")
    val currentRouteId: Long,
    @SerializedName("currentRouteName")
    val currentRouteName: String,
    @SerializedName("hasActiveTrip")
    val hasActiveTrip: Boolean,
    @SerializedName("inLineup")
    val inLineup: Boolean,
    @SerializedName("lineupPosition")
    val lineupPosition: Int?
)

data class RouteLineupGroupResponse(
    @SerializedName("routeId")
    val routeId: Long,
    @SerializedName("routeName")
    val routeName: String,
    @SerializedName("origin")
    val origin: String,
    @SerializedName("destination")
    val destination: String,
    @SerializedName("hasActiveTrip")
    val hasActiveTrip: Boolean,
    @SerializedName("activeDriverName")
    val activeDriverName: String?,
    @SerializedName("queue")
    val queue: List<LineupEntryResponse>
)

data class LineupManagerDashboardResponse(
    @SerializedName("profile")
    val profile: ProfileResponse,
    @SerializedName("routes")
    val routes: List<RouteOptionResponse>,
    @SerializedName("drivers")
    val drivers: List<StationDriverOptionResponse>,
    @SerializedName("routeLineups")
    val routeLineups: List<RouteLineupGroupResponse>
)

data class CheckInDriverRequest(
    @SerializedName("driverId")
    val driverId: String,
    @SerializedName("routeId")
    val routeId: Long
)

data class NotificationResponse(
    @SerializedName("notificationId")
    val notificationId: Long,
    @SerializedName("title")
    val title: String,
    @SerializedName("message")
    val message: String,
    @SerializedName("notificationType")
    val notificationType: String,
    @SerializedName("isRead")
    val isRead: Boolean,
    @SerializedName("createdAt")
    val createdAt: String
)

data class NotificationBoardResponse(
    @SerializedName("unreadCount")
    val unreadCount: Int,
    @SerializedName("notifications")
    val notifications: List<NotificationResponse>
)

data class FeedbackRecipientDriverResponse(
    @SerializedName("userId")
    val userId: String,
    @SerializedName("driverName")
    val driverName: String,
    @SerializedName("plateNumber")
    val plateNumber: String,
    @SerializedName("routeName")
    val routeName: String
)

data class FeedbackItemResponse(
    @SerializedName("feedbackId")
    val feedbackId: Long,
    @SerializedName("senderName")
    val senderName: String,
    @SerializedName("senderRole")
    val senderRole: String,
    @SerializedName("recipientName")
    val recipientName: String,
    @SerializedName("recipientRole")
    val recipientRole: String,
    @SerializedName("rating")
    val rating: Int,
    @SerializedName("subject")
    val subject: String?,
    @SerializedName("comment")
    val comment: String,
    @SerializedName("createdAt")
    val createdAt: String
)

data class SendFeedbackRequest(
    @SerializedName("recipientType")
    val recipientType: String,
    @SerializedName("recipientUserId")
    val recipientUserId: String?,
    @SerializedName("rating")
    val rating: Int,
    @SerializedName("subject")
    val subject: String?,
    @SerializedName("comment")
    val comment: String,
    @SerializedName("tripId")
    val tripId: Long? = null
)

data class FeedbackBoardResponse(
    @SerializedName("availableDrivers")
    val availableDrivers: List<FeedbackRecipientDriverResponse>,
    @SerializedName("receivedFeedbacks")
    val receivedFeedbacks: List<FeedbackItemResponse>,
    @SerializedName("sentFeedbacks")
    val sentFeedbacks: List<FeedbackItemResponse>
)
