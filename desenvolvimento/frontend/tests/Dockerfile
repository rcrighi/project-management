FROM node:22-alpine
WORKDIR /frontend
COPY tests/package.json tests/
RUN cd tests && npm install
COPY app app
COPY tests tests
WORKDIR /frontend/tests
CMD ["npm", "test"]
