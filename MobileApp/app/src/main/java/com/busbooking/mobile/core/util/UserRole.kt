package com.busbooking.mobile.core.util

/**
 * Defines the user roles supported by the Online Bus Ticket System.
 * Note: Although Administrator and Ticket Officer roles exist in the broader system,
 * the mobile application strictly caters to [PASSENGER] and [DRIVER].
 */
enum class UserRole(val roleName: String) {
    PASSENGER("Passenger"),
    DRIVER("Driver"),
    UNKNOWN("Unknown");

    companion object {
        fun fromString(value: String?): UserRole {
            return when (value?.trim()?.lowercase()) {
                "passenger" -> PASSENGER
                "driver" -> DRIVER
                else -> UNKNOWN
            }
        }
    }
}
