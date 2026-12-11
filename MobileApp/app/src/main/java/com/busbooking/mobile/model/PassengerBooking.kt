package com.busbooking.mobile.model

import com.google.gson.annotations.SerializedName

data class PassengerRoute(
    @SerializedName("routeId") val routeId: Long,
    @SerializedName("routeName") val routeName: String,
    @SerializedName("origin") val origin: String,
    @SerializedName("destination") val destination: String,
    @SerializedName("distanceKm") val distanceKm: Double? = null,
    @SerializedName("estimatedDurationMinutes") val estimatedDurationMinutes: Int? = null
) {
    override fun toString() = "$origin → $destination"
}

data class PassengerTrip(
    @SerializedName("tripId") val tripId: Long,
    @SerializedName("routeName") val routeName: String,
    @SerializedName("origin") val origin: String,
    @SerializedName("destination") val destination: String,
    @SerializedName("departureTime") val departureTime: String,
    @SerializedName("expectedArrival") val expectedArrival: String,
    @SerializedName("busName") val busName: String = "",
    @SerializedName("busPlateNumber") val busPlateNumber: String = "",
    @SerializedName("busLevel") val busLevel: String,
    @SerializedName("seatCapacity") val seatCapacity: Int,
    @SerializedName("seatsAvailable") val seatsAvailable: Int,
    @SerializedName("seatsHeld") val seatsHeld: Int = 0,
    @SerializedName("pricePerSeat") val pricePerSeat: Double,
    @SerializedName("driverName") val driverName: String,
    @SerializedName("averageRating") val averageRating: Double = 0.0,
    @SerializedName("feedbackCount") val feedbackCount: Int = 0
)

data class TripSeat(
    @SerializedName("tripSeatId") val tripSeatId: Long,
    @SerializedName("seatNumber") val seatNumber: String,
    @SerializedName("seatStatus") val seatStatus: String,
    @SerializedName("holdExpiresAt") val holdExpiresAt: String?,
    @SerializedName("heldByCurrentUser") val heldByCurrentUser: Boolean
)

data class CreateSeatHoldRequest(
    @SerializedName("seatCount") val seatCount: Int,
    @SerializedName("seatNumbers") val seatNumbers: List<String>? = null
)

data class SeatHold(
    @SerializedName("bookingId") val bookingId: Long,
    @SerializedName("tripId") val tripId: Long = 0L,
    @SerializedName("origin") val origin: String = "",
    @SerializedName("destination") val destination: String = "",
    @SerializedName("departureTime") val departureTime: String = "",
    @SerializedName("bookingReference") val bookingReference: String,
    @SerializedName("expiresAt") val expiresAt: String,
    @SerializedName("seatCount") val seatCount: Int,
    @SerializedName("seatNumbers") val seatNumbers: String,
    @SerializedName("pricePerSeat") val pricePerSeat: Double,
    @SerializedName("totalAmount") val totalAmount: Double
)

data class CompletePaymentRequest(
    @SerializedName("paymentMethod") val paymentMethod: String
)

data class PassengerTicket(
    @SerializedName("ticketId") val ticketId: Long,
    @SerializedName("tripId") val tripId: Long = 0L,
    @SerializedName("ticketNumber") val ticketNumber: String,
    @SerializedName("qrCodeToken") val qrCodeToken: String,
    @SerializedName("bookingReference") val bookingReference: String,
    @SerializedName("routeName") val routeName: String,
    @SerializedName("origin") val origin: String,
    @SerializedName("destination") val destination: String,
    @SerializedName("departureTime") val departureTime: String,
    @SerializedName("expectedArrival") val expectedArrival: String,
    @SerializedName("busName") val busName: String = "",
    @SerializedName("busPlateNumber") val busPlateNumber: String = "",
    @SerializedName("busLevel") val busLevel: String,
    @SerializedName("seatNumber") val seatNumber: String,
    @SerializedName("price") val price: Double,
    @SerializedName("ticketStatus") val ticketStatus: String
)

data class SimulatedPaymentResponse(
    @SerializedName("bookingReference") val bookingReference: String,
    @SerializedName("paymentMethod") val paymentMethod: String = "SIMULATED",
    @SerializedName("totalAmount") val totalAmount: Double,
    @SerializedName("tickets") val tickets: List<PassengerTicket>
)
