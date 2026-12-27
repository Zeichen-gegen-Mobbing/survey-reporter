variable "workload" {
  description = "Short workload name used in all resource names (CAF). Lowercase letters and digits, at most 7 characters, so that storage account and Key Vault names stay within 24 characters."
  type        = string
  default     = "survrep"

  validation {
    condition     = can(regex("^[a-z][a-z0-9]{1,6}$", var.workload))
    error_message = "workload must be 2-7 lowercase letters or digits and start with a letter."
  }
}

variable "environment" {
  description = "Environment name used in resource names, e.g. prd or dev."
  type        = string
  default     = "prd"

  validation {
    condition     = can(regex("^[a-z][a-z0-9]{1,3}$", var.environment))
    error_message = "environment must be 2-4 lowercase letters or digits and start with a letter."
  }
}

variable "name_suffix" {
  description = "Optional suffix for resource and app registration names, so several environments can share one resource group (e.g. the pull request number in staging)."
  type        = string
  default     = ""

  validation {
    condition     = can(regex("^[a-z0-9]{0,4}$", var.name_suffix))
    error_message = "name_suffix must be at most 4 lowercase letters or digits, so that storage account and Key Vault names stay within 24 characters."
  }
}

variable "location" {
  description = "Azure region of all resources except the Static Web App. It must be in the EU (NFR-23) and support Flex Consumption."
  type        = string
  default     = "germanywestcentral"

  validation {
    condition     = contains(keys(local.eu_region_abbreviations), var.location)
    error_message = "location must be one of the supported EU regions: ${join(", ", keys(local.eu_region_abbreviations))}."
  }
}

variable "static_web_app_location" {
  description = "Location of the Static Web App resource. Static Web Apps is offered in only one EU region, westeurope (not in Germany). The static content is distributed globally either way; this location only holds the resource itself."
  type        = string
  default     = "westeurope"

  validation {
    condition     = contains(keys(local.static_web_app_region_abbreviations), var.static_web_app_location)
    error_message = "static_web_app_location must be an EU region that offers Static Web Apps: ${join(", ", keys(local.static_web_app_region_abbreviations))}."
  }
}

variable "function_instance_memory_mb" {
  description = "Instance memory of the Flex Consumption Function App in MB. Microsoft recommends 2048 as the default."
  type        = number
  default     = 2048

  validation {
    condition     = contains([512, 2048, 4096], var.function_instance_memory_mb)
    error_message = "function_instance_memory_mb must be 512, 2048 or 4096."
  }
}

variable "function_maximum_instance_count" {
  description = "Upper limit of on-demand instances of the Function App. Caps cost if the API is flooded (NFR-51)."
  type        = number
  default     = 10

  validation {
    condition     = var.function_maximum_instance_count >= 1 && var.function_maximum_instance_count <= 1000
    error_message = "function_maximum_instance_count must be between 1 and 1000."
  }
}

variable "lamapoll_survey_name" {
  description = "Exact name of the survey in LamaPoll."
  type        = string
  default     = "zgm-v"
}
