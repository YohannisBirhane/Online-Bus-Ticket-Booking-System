package com.busbooking.mobile.features.auth.ui

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.Card
import androidx.compose.material3.CardDefaults
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Scaffold
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.text.input.PasswordVisualTransformation
import androidx.compose.ui.unit.dp
import androidx.lifecycle.viewmodel.compose.viewModel
import com.busbooking.mobile.core.ui.components.AppButton
import com.busbooking.mobile.core.ui.components.AppTextField
import com.busbooking.mobile.core.ui.components.AppTopBar
import com.busbooking.mobile.core.util.UserRole

@Composable
fun RegisterScreen(
    onNavigateBack: () -> Unit,
    onNavigateToPassenger: () -> Unit,
    viewModel: AuthViewModel = viewModel()
) {
    val uiState by viewModel.uiState.collectAsState()

    LaunchedEffect(uiState.authenticatedRole) {
        if (uiState.authenticatedRole == UserRole.PASSENGER) {
            viewModel.clearAuthNavigation()
            onNavigateToPassenger()
        }
    }

    Scaffold(
        topBar = {
            AppTopBar(
                title = "Create Passenger Account",
                canNavigateBack = true,
                onNavigateBack = onNavigateBack
            )
        }
    ) { paddingValues ->
        Column(
            modifier = Modifier
                .fillMaxSize()
                .padding(paddingValues)
                .padding(24.dp)
                .verticalScroll(rememberScrollState()),
            horizontalAlignment = Alignment.CenterHorizontally,
            verticalArrangement = Arrangement.Center
        ) {
            Card(
                modifier = Modifier.fillMaxWidth(),
                colors = CardDefaults.cardColors(
                    containerColor = MaterialTheme.colorScheme.surface
                ),
                elevation = CardDefaults.cardElevation(defaultElevation = 2.dp)
            ) {
                Column(
                    modifier = Modifier
                        .fillMaxWidth()
                        .padding(20.dp)
                ) {
                    AppTextField(
                        value = uiState.fullNameInput,
                        onValueChange = viewModel::onFullNameChanged,
                        label = "Full Name",
                        placeholder = "Abebe Kebede",
                        isError = uiState.errorMessage != null
                    )

                    Spacer(modifier = Modifier.height(16.dp))

                    AppTextField(
                        value = uiState.emailInput,
                        onValueChange = viewModel::onEmailChanged,
                        label = "Email Address",
                        placeholder = "abebe@example.com",
                        keyboardOptions = KeyboardOptions(keyboardType = KeyboardType.Email),
                        isError = uiState.errorMessage != null
                    )

                    Spacer(modifier = Modifier.height(16.dp))

                    AppTextField(
                        value = uiState.phoneInput,
                        onValueChange = viewModel::onPhoneChanged,
                        label = "Phone Number",
                        placeholder = "+251 911 234 567",
                        keyboardOptions = KeyboardOptions(keyboardType = KeyboardType.Phone),
                        isError = uiState.errorMessage != null
                    )

                    Spacer(modifier = Modifier.height(16.dp))

                    AppTextField(
                        value = uiState.passwordInput,
                        onValueChange = viewModel::onPasswordChanged,
                        label = "Password",
                        placeholder = "••••••••",
                        visualTransformation = PasswordVisualTransformation(),
                        keyboardOptions = KeyboardOptions(keyboardType = KeyboardType.Password),
                        isError = uiState.errorMessage != null,
                        errorMessage = uiState.errorMessage
                    )

                    Spacer(modifier = Modifier.height(24.dp))

                    AppButton(
                        text = "Register",
                        onClick = viewModel::register,
                        isLoading = uiState.isLoading
                    )
                }
            }

            Spacer(modifier = Modifier.height(20.dp))

            Row(
                verticalAlignment = Alignment.CenterVertically
            ) {
                Text(
                    text = "Already have an account?",
                    style = MaterialTheme.typography.bodyMedium
                )
                TextButton(onClick = onNavigateBack) {
                    Text(
                        text = "Sign In",
                        fontWeight = FontWeight.Bold
                    )
                }
            }
        }
    }
}
