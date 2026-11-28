package com.busbooking.mobile.navigation

/**
 * Defines destination routes used by Jetpack Compose Navigation.
 */
sealed class NavRoutes(val route: String) {
    // Auth routes
    data object Login : NavRoutes("auth/login")
    data object Register : NavRoutes("auth/register")

    // Role-specific main entry routes
    data object PassengerDashboard : NavRoutes("passenger/dashboard")
    data object DriverDashboard : NavRoutes("driver/dashboard")
}
