
pipeline {
    agent any

    stages {
        stage('Build ServiceA') {
            steps {
                bat 'dotnet build ServiceA/ServiceA.csproj'
            }
        }

        stage('Build ServiceB') {
            steps {
                bat 'dotnet build ServiceB/ServiceB.csproj'
            }
        }

        stage('Build Docker ServiceA') {
            steps {
                bat '"C:/Users/Nada/AppData/Local/Programs/DockerDesktop/resources/bin/docker.exe" build -t scm-403-servicea ./ServiceA'
            }
        }

        stage('Build Docker ServiceB') {
            steps {
                bat '"C:/Users/Nada/AppData/Local/Programs/DockerDesktop/resources/bin/docker.exe" build -t scm-403-serviceb ./ServiceB'
            }
        }
    }

    post {
        success {
            echo 'SCM-403 Pipeline completed successfully!'
        }
        failure {
            echo 'SCM-403 Pipeline failed!'
        }
    }
}
