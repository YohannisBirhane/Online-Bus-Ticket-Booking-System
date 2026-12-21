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
    val seatNumber: Int,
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

data class DriverDashboard(
    @SerializedName("profile")
    val profile: ProfileResponse,
    @SerializedName("assignment")
    val assignment: DriverAssignment,
    @SerializedName("trips")
    val trips: List<DriverTrip>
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
    val seatNumber: Int,
    @SerializedName("seatsBought")
    val seatsBought: Int,
    @SerializedName("totalAmount")
    val totalAmount: Double,
    @SerializedName("issuedAt")
    val issuedAt: String,
    @SerializedName("departureTime")
    val departureTime: String,
    @SerializedName("ticketStatus")
    val ticketStatus: String
)
