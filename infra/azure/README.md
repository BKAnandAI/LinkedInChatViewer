# Azure infrastructure (staging and production)

Target: one Linux VM per environment running the Web API, the Worker (sync job) and PostgreSQL, with secrets in Key Vault.
Replace the placeholders in `<angle brackets>`. Run once by an Azure admin, then keep the commands here as the record.

## 1. Resource groups and VM
```bash
az group create -n rg-linkedinchat-staging -l centralindia
az group create -n rg-linkedinchat-prod    -l centralindia

az vm create -g rg-linkedinchat-prod -n vm-linkedinchat-prod \
  --image Ubuntu2204 --size Standard_B2as_v2 --admin-username azureadmin --generate-ssh-keys \
  --assign-identity '[system]' --public-ip-sku Standard --nsg-rule NONE
```

## 2. Network rules (NSG)
| Port | Allow from | Why |
|---|---|---|
| 443 | Internet | Managers and Unipile webhooks |
| 22 | Office or VPN range only | Administration |
| 5432 | Nobody | PostgreSQL listens on localhost only |

```bash
az network nsg rule create -g rg-linkedinchat-prod --nsg-name <nsg> -n https --priority 100 --destination-port-ranges 443 --access Allow --protocol Tcp
az network nsg rule create -g rg-linkedinchat-prod --nsg-name <nsg> -n ssh   --priority 110 --destination-port-ranges 22  --source-address-prefixes <office-cidr> --access Allow --protocol Tcp
```

## 3. Key Vault and secrets
```bash
az keyvault create -g rg-linkedinchat-prod -n kv-linkedinchat-prod --enable-rbac-authorization true
az keyvault secret set --vault-name kv-linkedinchat-prod -n Unipile--ApiKey --value '<key>'
az keyvault secret set --vault-name kv-linkedinchat-prod -n ConnectionStrings--Default --value '<app_rw connection string>'
```
Roles: the VM managed identity gets **Key Vault Secrets User**; `sg-lic-admins` gets **Key Vault Secrets Officer**. Nobody else.

## 4. Backups
- Nightly `pg_dump` to a private storage account, keep 30 days, test a restore every quarter.
- Enable Azure VM disk snapshots as a second layer.

## 5. Deployment
GitHub Actions deploys through a self-hosted runner installed on the VM (see `.github/workflows/deploy-staging.yml`).
No SSH keys or passwords are stored in GitHub.

## Estimated monthly cost
See `docs/requirements/approved-requirements.md`, section Monthly running cost.
