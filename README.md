# SCM-403 – Equipment Rental Management System

## Project Overview
This project implements a microservices-based Equipment Rental Management System.

It consists of two main services:
- **ServiceA:** Manages rental operations and provides REST, SOAP, and WebSocket endpoints.
- **ServiceB:** Manages resource capacity and reservations using gRPC communication.

## Technologies Used
- C# / .NET 10
- ASP.NET Core Web API
- REST API
- SOAP (CoreWCF)
- gRPC
- WebSockets
- JWT Authentication
- Docker & Docker Compose
- Kubernetes configuration
- Jenkins
- GitHub Actions

## Main Features

### ServiceA
- Create, retrieve, update, and delete rental records.
- REST API endpoints.
- SOAP availability service.
- WebSocket notifications.
- JWT authentication and role-based authorization.

### ServiceB
- Resource capacity management.
- Reservation and capacity operations.
- gRPC communication with ServiceA.

## Authentication
JWT tokens are used to authenticate users.

- Admin users can perform authorized update and delete operations.
- Regular users have restricted permissions.

## Docker Setup
The project includes Dockerfiles for both services and a Docker Compose configuration.

To build and run the containers:

```bash
docker compose up --build
```

## Jenkins CI/CD
A Jenkinsfile is included in the project.

The pipeline performs:
1. Build ServiceA.
2. Build ServiceB.
3. Build Docker image for ServiceA.
4. Build Docker image for ServiceB.

## GitHub Actions
A GitHub Actions workflow is included to automate the build process.

## Kubernetes
Kubernetes deployment and service configuration files are available in the `k8s` directory.

## Evidence
Screenshots demonstrating API tests, authentication, service communication, Docker, and CI/CD execution are available in the `evidence` folder.

## Repository Structure

```text
SCM-403/
├── ServiceA/
├── ServiceB/
├── k8s/
├── evidence/
├── .github/workflows/
├── docker-compose.yml
├── Jenkinsfile
└── README.md
```

## Project Information
Course: SCM-403

Project: Equipment Rental Management System