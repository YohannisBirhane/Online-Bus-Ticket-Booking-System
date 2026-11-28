package com.busbooking.mobile.features.driver.ui

import androidx.lifecycle.ViewModel
import androidx.lifecycle.viewModelScope
import com.busbooking.mobile.core.network.NetworkResult
import com.busbooking.mobile.features.driver.data.repository.DriverRepository
import com.busbooking.mobile.features.driver.data.repository.DriverRepositoryImpl
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.update
import kotlinx.coroutines.launch

data class DriverDashboardUiState(
    val isLoading: Boolean = false,
    val assignedTripsCount: Int = 0,
    val errorMessage: String? = null
)

class DriverDashboardViewModel(
    private val repository: DriverRepository = DriverRepositoryImpl()
) : ViewModel() {

    private val _uiState = MutableStateFlow(DriverDashboardUiState())
    val uiState: StateFlow<DriverDashboardUiState> = _uiState.asStateFlow()

    init {
        loadAssignedTrips()
    }

    fun loadAssignedTrips() {
        viewModelScope.launch {
            _uiState.update { it.copy(isLoading = true, errorMessage = null) }
            when (val result = repository.getAssignedTrips()) {
                is NetworkResult.Success -> {
                    _uiState.update {
                        it.copy(
                            isLoading = false,
                            assignedTripsCount = result.data.size,
                            errorMessage = null
                        )
                    }
                }
                is NetworkResult.Error -> {
                    _uiState.update {
                        it.copy(
                            isLoading = false,
                            assignedTripsCount = 0,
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
