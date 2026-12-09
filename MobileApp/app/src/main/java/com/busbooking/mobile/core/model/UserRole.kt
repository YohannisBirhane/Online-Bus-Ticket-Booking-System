package com.busbooking.mobile.core.model

/**
 * Roles supported by the mobile application.
 * Administrator and Ticket Officer roles belong to the desktop application.
 */
enum class UserRole(val roleName: String) {
    PASSENGER("Passenger"),
    DRIVER("Driver"),
    UNKNOWN("Unknown");

    val isMobileSupported: Boolean
        get() = this == PASSENGER || this == DRIVER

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
