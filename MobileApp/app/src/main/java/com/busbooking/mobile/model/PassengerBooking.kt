package com.busbooking.mobile.model

import com.google.gson.annotations.SerializedName

data class PassengerRoute(
    @SerializedName("routeId") val routeId: Long,
    @SerializedName("routeName") val routeName: String,
    @SerializedName("origin") val origin: String,
    @SerializedName("destination") val destination: String
) {
    override fun toString() = "$origin to $destination"
}

data class PassengerTrip(
    @SerializedName("tripId") val tripId: Long,
    @SerializedName("routeName") val routeName: String,
    @SerializedName("origin") val origin: String,
    @SerializedName("destination") val destination: String,
    @SerializedName("departureTime") val departureTime: String,
    @SerializedName("expectedArrival") val expectedArrival: String,
    @SerializedName("busLevel") val busLevel: String,
    @SerializedName("seatCapacity") val seatCapacity: Int,
    @SerializedName("seatsAvailable") val seatsAvailable: Int,
    @SerializedName("pricePerSeat") val pricePerSeat: Double,
    @SerializedName("driverName") val driverName: String
)

data class CreateSeatHoldRequest(
    @SerializedName("seatCount") val seatCount: Int
)

data class SeatHold(
    @SerializedName("bookingId") val bookingId: Long,
    @SerializedName("bookingReference") val bookingReference: String,
    @SerializedName("expiresAt") val expiresAt: String,
    @SerializedName("seatCount") val seatCount: Int,
    @SerializedName("seatNumbers") val seatNumbers: String,
    @SerializedName("pricePerSeat") val pricePerSeat: Double,
    @SerializedName("totalAmount") val totalAmount: Double
)

data class PassengerTicket(
    @SerializedName("ticketId") val ticketId: Long,
    @SerializedName("ticketNumber") val ticketNumber: String,
    @SerializedName("qrCodeToken") val qrCodeToken: String,
    @SerializedName("bookingReference") val bookingReference: String,
    @SerializedName("routeName") val routeName: String,
    @SerializedName("origin") val origin: String,
    @SerializedName("destination") val destination: String,
    @SerializedName("departureTime") val departureTime: String,
    @SerializedName("expectedArrival") val expectedArrival: String,
    @SerializedName("busLevel") val busLevel: String,
    @SerializedName("seatNumber") val seatNumber: String,
    @SerializedName("price") val price: Double,
    @SerializedName("ticketStatus") val ticketStatus: String
)

data class SimulatedPaymentResponse(
    @SerializedName("bookingReference") val bookingReference: String,
    @SerializedName("totalAmount") val totalAmount: Double,
    @SerializedName("tickets") val tickets: List<PassengerTicket>
)
