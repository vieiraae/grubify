# Grubify - Food Delivery App

A modern food delivery application built with React TypeScript frontend and .NET backend, designed for deployment to Azure Container Apps using Azure Developer CLI (azd).

## 🍕 Features

- **Modern UI**: Beautiful, responsive design inspired by popular food delivery apps
- **Real Food Content**: Sample restaurants and food items with real images from Unsplash
- **Complete Food Delivery Flow**: Browse restaurants → Add to cart → Checkout → Track orders
- **Azure Container Apps**: Scalable, serverless container hosting
- **Azure Developer CLI**: One-command deployment and management

## 🏗️ Architecture

- **Frontend**: React 18 + TypeScript + Material-UI
- **Backend**: .NET 9 Web API with RESTful endpoints
- **Infrastructure**: Azure Container Apps + Container Registry
- **Deployment**: Azure Developer CLI (azd)
- **Image Builds**: Built in the cloud by Azure Container Registry (ACR Tasks) — no local Docker required

## 🚀 Complete Deployment Guide

This guide deploys Grubify together with an [Azure SRE Agent](https://learn.microsoft.com/en-us/azure/sre-agent/overview) that investigates production incidents and files GitHub issues. Failures are triggered from the app's own UI, so no extra scripts or redeployments are needed during a demo.

## 📋 Prerequisites

Before deploying Grubify, ensure you have the following tools installed:

### Required Tools
- **[Azure Developer CLI (azd)](https://learn.microsoft.com/en-us/azure/developer/azure-developer-cli/install-azd)** - Latest version
- **[Azure CLI](https://docs.microsoft.com/en-us/cli/azure/install-azure-cli)** - Used to get SRE Agent access tokens
- **Python 3.9+** - Runs the SRE Agent setup hook (standard library only, no packages to install)
- **Azure Subscription** - With Owner, or Contributor + User Access Administrator, permissions (the SRE Agent needs role assignments)
- **GitHub repository** - A fork of this repo with **Issues enabled**, so the SRE Agent can create issues

### ☁️ Cloud Container Builds
Docker is **not** required on your machine. Both services are configured with `docker.remoteBuild: true` in `azure.yaml`, so `azd up` / `azd deploy` uploads each service's source (filtered by its `.dockerignore`) to Azure Container Registry, which builds the image with ACR Tasks and pushes it to the registry.

## 🚀 Quick Start

### Theme toggle preview

The light/dark theme toggle is controlled by `REACT_APP_THEME_TOGGLE_ENABLED` and is disabled by default. Enable `themeToggleEnabled` only in the owner's preview deployment. The success signal is that the owner can switch the page palette between light and dark modes.

### Cart item quantity validation

The API rejects nonpositive quantities on cart item updates. Updates with quantity `0` or less return HTTP 400 without changing the cart, while positive quantities still update it.

### V2 standard payment preview

V2 standard payment processing is controlled by `FeatureFlags:EnableV2StandardPayments` and is disabled by default. Enable it only in the owner's preview deployment. The production endpoint is configured by `PaymentGateway:V2Url`. The API recalculates item prices from its catalog and sends the checkout subtotal, tax, and delivery fee to the gateway. An order is created only after the gateway returns a successful HTTP response with `success: true`; declines, timeouts, and invalid responses continue to return `PAYMENT_ERROR`.

Grubify Pay processing is controlled separately by `FeatureFlags:EnableGrubifyPayPayments` and is disabled by default. Enable it only in the owner's preview deployment, and configure its production HTTPS endpoint with `PaymentGateway:GrubifyPayUrl` (or `PaymentGateway__GrubifyPayUrl` as an environment variable). The API creates an order only after the gateway returns a successful HTTP response with `success: true`; declines, timeouts, and invalid responses continue to return `PAYMENT_ERROR`. The preview signal is that confirmed gateway responses create orders while declines and request failures do not.

### Non-empty order validation preview

Empty-order rejection is controlled by `FeatureFlags:RequireNonEmptyOrderItems` for general validation, and V2 standard-payment preview also rejects empty orders whenever `FeatureFlags:EnableV2StandardPayments` is enabled. Both flags are disabled by default; enable V2 standard payments only in the owner's preview deployment. The signal is that an empty V2 order returns HTTP 400 without sending a payment request to the gateway.

### 1. Prerequisites Check
Before starting, run our prerequisites check script:

```bash
./scripts/check-prerequisites.sh
```

### 2. Initial Azure Setup

```bash
# Clone your fork of the repository
git clone https://github.com/<your-github-user>/grubify.git
cd grubify

# Login to Azure
azd auth login
az login

# Create an environment and pick a region where Azure SRE Agent is available
azd env new grubify --location eastus2
```

The SRE Agent connects to the GitHub repository of your `origin` remote. To use a different repository, run `azd env set GITHUB_REPO <owner>/<repo>`.

### 3. Deploy Infrastructure, Apps and SRE Agent

```bash
azd up
```

This creates:
- **Resource Group**: `rg-grubify-app`
- **Container Registry**: `crgrubify<unique-suffix>` (registry names must be globally unique)
- **Container Apps Environment**: `cae-grubify`, with the Log Analytics workspace `cae-grubify-logs`
- **API Container App**: `ca-grubify-api`
- **Frontend Container App**: `ca-grubify-frontend`
- **Application Insights**: `appi-grubify`
- **Metric alert**: `alert-grubify-api-http-5xx` (more than 5 HTTP 5xx responses from the API in 5 minutes)
- **Azure SRE Agent**: `sre-grubify-<unique-suffix>`, with Reader, monitoring, Log Analytics and Container Apps Contributor access to the resource group

After provisioning, the `postprovision` hook runs [`scripts/setup_sre_agent.py`](scripts/setup_sre_agent.py), which:
1. Uploads the knowledge base in [`sre-agent/knowledge`](sre-agent/knowledge): the app architecture, an HTTP 5xx runbook and the incident report template.
2. Creates the `incident-handler` subagent defined in [`sre-agent/agents`](sre-agent/agents).
3. Connects Azure Monitor and adds a response plan that sends `alert-grubify-api-http-5xx` to `incident-handler` in autonomous mode.
4. Connects your GitHub repository.

### 4. Authorize GitHub (one time)

The first time, the setup script prints a GitHub OAuth URL. Open it, authorize the Azure SRE Agent, then press Enter. If you ran `azd up` without an interactive terminal, finish the setup after authorizing with:

```bash
python3 scripts/setup_sre_agent.py
```

The script is idempotent and can be re-run at any time.

## 🔥 SRE Scenarios

These scenarios illustrate application failures triggered from the UI; the memory leak has since been fixed.

| Scenario | How to trigger | What happens |
|---|---|---|
| **Memory leak (fixed)** | Click **Hot Deals** in the top bar and leave the page open | The page refreshes deals every 3 seconds. Promo banners are now rendered once per deal and kept in a cache with one entry per deal, so repeated refreshes no longer grow retained memory. |
| **Payment failures** | In the owner's Grubify Pay preview, have the configured gateway decline or time out | Checkout returns HTTP 500 (`PAYMENT_ERROR`) and does not create an order. Other payment methods keep working. |

Within a few minutes of the 5xx errors, `alert-grubify-api-http-5xx` fires. The SRE Agent then picks up the incident, follows the runbook, finds the faulty code in the repository and creates a GitHub issue with the root cause, evidence and remediation. Follow the investigation at [sre.azure.com](https://sre.azure.com).

The Hot Deals cache is bounded to one banner per deal, preventing the former memory leak during repeated polling.

## 🧹 Clean Up

```bash
azd down --force --purge
```
