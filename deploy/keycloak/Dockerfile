FROM quay.io/keycloak/keycloak:26.3.3
# Keycloak replaces ${CLIENT_URL} from the container environment when it imports the realm.
COPY campusly-realm.azure.json /opt/keycloak/data/import/campusly-realm.json
