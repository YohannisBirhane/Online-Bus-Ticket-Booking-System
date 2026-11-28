package com.busbooking.mobile.core.network

/**
 * A sealed class representing the result of a network/repository operation.
 * Encapsulates Loading, Success, and Error states cleanly for presentation.
 */
sealed class NetworkResult<out T> {
    data object Idle : NetworkResult<Nothing>()
    data object Loading : NetworkResult<Nothing>()
    data class Success<out T>(val data: T) : NetworkResult<T>()
    data class Error(val message: String, val code: Int? = null) : NetworkResult<Nothing>()
}
