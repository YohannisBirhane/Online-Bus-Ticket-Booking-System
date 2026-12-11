package com.busbooking.mobile.model

import com.google.gson.annotations.SerializedName

data class CreateDriverTripRequest(
    @SerializedName("departureTime")
    val departureTime: String,
    @SerializedName("expectedArrival")
    val expectedArrival: String
)

data class CreateDriverTripResponse(
    @SerializedName("trip_id")
    val tripId: Long,
    @SerializedName("message")
    val message: String
)

data class DriverWorkspaceResponse(
    @SerializedName("assignment")
    val assignment: DriverAssignment?,
    @SerializedName("trips")
    val trips: List<DriverTrip>
)

data class DriverAssignment(
    @SerializedName("driverName")
    val driverName: String,
    @SerializedName("phoneNumber")
    val phoneNumber: String,
    @SerializedName("licenseNumber")
    val licenseNumber: String,
    @SerializedName("licenseExpiry")
    val licenseExpiry: String?,
    @SerializedName("busPlateNumber")
    val busPlateNumber: String,
    @SerializedName("busName")
    val busName: String?,
    @SerializedName("busLevel")
    val busLevel: String,
    @SerializedName("seatCapacity")
    val seatCapacity: Int,
    @SerializedName("origin")
    val origin: String,
    @SerializedName("destination")
    val destination: String,
    @SerializedName("pricePerSeat")
    val pricePerSeat: Double
)

data class DriverTrip(
    @SerializedName("tripId")
    val tripId: Long,
    @SerializedName("departureTime")
    val departureTime: String,
    @SerializedName("expectedArrival")
    val expectedArrival: String,
    @SerializedName("tripStatus")
    val tripStatus: String,
    @SerializedName("seatCapacity")
    val seatCapacity: Int,
    @SerializedName("seatsRemaining")
    val seatsRemaining: Int,
    @SerializedName("ticketsSold")
    val ticketsSold: Int,
    @SerializedName("passengers")
    val passengers: List<DriverPassenger>
)

data class DriverPassenger(
    @SerializedName("passengerId")
    val passengerId: String,
    @SerializedName("fullName")
    val fullName: String,
    @SerializedName("phoneNumber")
    val phoneNumber: String,
    @SerializedName("ticketCount")
    val ticketCount: Int,
    @SerializedName("seatNumbers")
    val seatNumbers: String
)
