package com.busbooking.mobile.navigation

import androidx.compose.runtime.Composable
import androidx.compose.ui.Modifier
import androidx.navigation.NavHostController
import androidx.navigation.compose.NavHost
import androidx.navigation.compose.composable
import androidx.navigation.compose.rememberNavController
import com.busbooking.mobile.features.auth.ui.LoginScreen
import com.busbooking.mobile.features.auth.ui.RegisterScreen
import com.busbooking.mobile.features.driver.ui.DriverDashboardScreen
import com.busbooking.mobile.features.passenger.ui.PassengerDashboardScreen

@Composable
fun AppNavGraph(
    modifier: Modifier = Modifier,
    navController: NavHostController = rememberNavController(),
    startDestination: String = NavRoutes.Login.route
) {
    NavHost(
        navController = navController,
        startDestination = startDestination,
        modifier = modifier
    ) {
        // Authentication Flows
        composable(NavRoutes.Login.route) {
            LoginScreen(
                onNavigateToRegister = {
                    navController.navigate(NavRoutes.Register.route)
                },
                onNavigateToPassenger = {
                    navController.navigate(NavRoutes.PassengerDashboard.route) {
                        popUpTo(NavRoutes.Login.route) { inclusive = true }
                    }
                },
                onNavigateToDriver = {
                    navController.navigate(NavRoutes.DriverDashboard.route) {
                        popUpTo(NavRoutes.Login.route) { inclusive = true }
                    }
                }
            )
        }

        composable(NavRoutes.Register.route) {
            RegisterScreen(
                onNavigateBack = {
                    navController.popBackStack()
                },
                onNavigateToPassenger = {
                    navController.navigate(NavRoutes.PassengerDashboard.route) {
                        popUpTo(NavRoutes.Login.route) { inclusive = true }
                    }
                }
            )
        }

        // Passenger Destination
        composable(NavRoutes.PassengerDashboard.route) {
            PassengerDashboardScreen(
                onLogout = {
                    navController.navigate(NavRoutes.Login.route) {
                        popUpTo(0) { inclusive = true }
                    }
                }
            )
        }

        // Driver Destination
        composable(NavRoutes.DriverDashboard.route) {
            DriverDashboardScreen(
                onLogout = {
                    navController.navigate(NavRoutes.Login.route) {
                        popUpTo(0) { inclusive = true }
                    }
                }
            )
        }
    }
}
