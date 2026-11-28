package com.busbooking.mobile.features.passenger.ui

import androidx.lifecycle.ViewModel
import androidx.lifecycle.viewModelScope
import com.busbooking.mobile.core.network.NetworkResult
import com.busbooking.mobile.features.passenger.data.repository.PassengerRepository
import com.busbooking.mobile.features.passenger.data.repository.PassengerRepositoryImpl
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.update
import kotlinx.coroutines.launch

data class PassengerDashboardUiState(
    val isLoading: Boolean = false,
    val upcomingTripsCount: Int = 0,
    val errorMessage: String? = null
)

class PassengerDashboardViewModel(
    private val repository: PassengerRepository = PassengerRepositoryImpl()
) : ViewModel() {

    private val _uiState = MutableStateFlow(PassengerDashboardUiState())
    val uiState: StateFlow<PassengerDashboardUiState> = _uiState.asStateFlow()

    init {
        loadDashboardData()
    }

    fun loadDashboardData() {
        viewModelScope.launch {
            _uiState.update { it.copy(isLoading = true, errorMessage = null) }
            when (val result = repository.getMyBookings()) {
                is NetworkResult.Success -> {
                    _uiState.update {
                        it.copy(
                            isLoading = false,
                            upcomingTripsCount = result.data.size,
                            errorMessage = null
                        )
                    }
                }
                is NetworkResult.Error -> {
                    // For initial stage before backend deployment, present a clean empty/ready state without crashing
                    _uiState.update {
                        it.copy(
                            isLoading = false,
                            upcomingTripsCount = 0,
                            errorMessage = null
                        )
                    }
                }
                else -> {
                    _uiState.update { it.copy(isLoading = false) }
                }
            }
        }
    }
}
