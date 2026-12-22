#!/usr/bin/env bash
# Initializes OpenTofu with the remote state in Azure (see infra/README.md).
# Run from the infra folder. Expects these environment variables:
# ARM_CLIENT_ID, ARM_TENANT_ID, ARM_SUBSCRIPTION_ID (OIDC identity),
# TFSTATE_RESOURCE_GROUP and TFSTATE_STORAGE_ACCOUNT (state storage).
set -euo pipefail

for name in ARM_CLIENT_ID ARM_TENANT_ID ARM_SUBSCRIPTION_ID TFSTATE_RESOURCE_GROUP TFSTATE_STORAGE_ACCOUNT; do
  if [ -z "${!name:-}" ]; then
    echo "::error::${name} is empty. Set the secrets and variables described in infra/README.md."
    exit 1
  fi
done

tofu init \
  -backend-config="resource_group_name=${TFSTATE_RESOURCE_GROUP}" \
  -backend-config="storage_account_name=${TFSTATE_STORAGE_ACCOUNT}" \
  -backend-config="container_name=tfstate" \
  -backend-config="key=survey-reporter.tfstate" \
  -backend-config="use_oidc=true" \
  -backend-config="use_azuread_auth=true"
