# Names follow the Microsoft Cloud Adoption Framework (CAF), like ../naming.tf.
# Each resource sets its name directly. The workload resource group name must
# be the same as in ../main.tf, because the main configuration looks it up by
# name. The region abbreviations are in locals.tf and must match ../locals.tf.

resource "random_string" "suffix" {
  length  = 4
  lower   = true
  numeric = true
  upper   = false
  special = false
}
