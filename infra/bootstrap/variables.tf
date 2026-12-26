variable "workload" {
  description = "Short workload name used in all resource names (CAF). Must match the main configuration."
  type        = string
  default     = "survrep"

  validation {
    condition     = can(regex("^[a-z][a-z0-9]{1,6}$", var.workload))
    error_message = "workload must be 2-7 lowercase letters or digits and start with a letter."
  }
}

variable "environment" {
  description = "Environment name used in resource names. Must match the main configuration."
  type        = string
  default     = "prd"

  validation {
    condition     = can(regex("^[a-z][a-z0-9]{1,3}$", var.environment))
    error_message = "environment must be 2-4 lowercase letters or digits and start with a letter."
  }
}

variable "location" {
  description = "Azure region of the resource groups and the state storage. It must be in the EU (NFR-23)."
  type        = string
  default     = "germanywestcentral"

  validation {
    condition     = contains(keys(local.eu_region_abbreviations), var.location)
    error_message = "location must be one of the supported EU regions: ${join(", ", keys(local.eu_region_abbreviations))}."
  }
}

variable "github_owner" {
  description = "GitHub organization or user that owns the repository."
  type        = string
  default     = "Zeichen-gegen-Mobbing"
}

variable "github_repository" {
  description = "GitHub repository that runs the Infrastructure and deploy workflow."
  type        = string
  default     = "survey-reporter"
}

variable "staging_budget_amount" {
  description = "Monthly budget of the staging resource group in the billing currency of the subscription. An alert is sent at 80 %."
  type        = number
  default     = 10
}
