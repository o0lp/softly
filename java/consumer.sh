#!/bin/sh
# Uses the finished jar as another project would: with an older JUnit, and with TestNG.
set -eu
jar=$(realpath "$1")
pom=$(realpath "$(dirname "$0")/pom.xml")
version=$(basename "$jar" .jar | sed 's/^softly-//')
mvn -q -B -ntp org.apache.maven.plugins:maven-install-plugin:3.1.4:install-file -Dfile="$jar" -DpomFile="$pom"
cd "$(mktemp -d)"
# Paths in a report start in the repository, which is not the one that a build is about.
unset GITHUB_ACTIONS
git init -q .
mkdir -p junit/src/test/java/shop junit/src/test/resources testng/src/test/java/shop

write_pom() {
    cat > "$1/pom.xml" <<XML
<project xmlns="http://maven.apache.org/POM/4.0.0">
  <modelVersion>4.0.0</modelVersion>
  <groupId>shop</groupId>
  <artifactId>$1</artifactId>
  <version>1</version>
  <properties>
    <maven.compiler.release>17</maven.compiler.release>
    <project.build.sourceEncoding>UTF-8</project.build.sourceEncoding>
  </properties>
  <dependencies>
    <dependency>
      <groupId>com.o0lp</groupId>
      <artifactId>softly</artifactId>
      <version>$version</version>
      <scope>test</scope>
    </dependency>
    <dependency>
      <groupId>$2</groupId>
      <artifactId>$3</artifactId>
      <version>$4</version>
      <scope>test</scope>
    </dependency>
  </dependencies>
  <build>
    <plugins>
      <plugin>
        <artifactId>maven-surefire-plugin</artifactId>
        <version>3.5.4</version>
      </plugin>
    </plugins>
  </build>
</project>
XML
    cat > "$1/src/test/java/shop/CartTest.java" <<JAVA
package shop;

import static com.o0lp.softly.Softly.step;
import static com.o0lp.softly.Softly.verify;

import $5;

public class CartTest {
    @Test
    public void addsTax() {
        step("Add a chair");
        var total = 100;
        verify(total).isEqualTo(108).isGreaterThan(200);
        verify("password=hidden", "page").isEmpty();
    }
}
JAVA
}

write_pom junit org.junit.jupiter junit-jupiter 5.10.0 org.junit.jupiter.api.Test
echo "junit.jupiter.extensions.autodetection.enabled=true" > junit/src/test/resources/junit-platform.properties
write_pom testng org.testng testng 7.5.1 org.testng.annotations.Test

for project in junit testng; do
    # The command of the report has to run the test, so it is the one that is used here.
    if (cd "$project" && mvn -B -ntp test -Dtest=shop.CartTest#addsTax) > "$project.log" 2>&1; then
        echo "The test of $project should fail."; exit 1
    fi
    for text in "3 soft assertion(s) failed." "BUG REPORT: copy everything" \
        "CartTest.addsTax: total (expected 108, but was 100) and 2 more" "1. Add a chair" \
        "mvn test -Dtest=shop.CartTest#addsTax" "src/test/java/shop/CartTest.java:13" "password=\*\*\*"; do
        grep -q "$text" "$project.log" || { cat "$project.log"; echo "No '$text' with $project."; exit 1; }
    done
    if grep -q "=hidden" "$project.log"; then cat "$project.log"; echo "A secret with $project."; exit 1; fi
done
echo "The package works."
